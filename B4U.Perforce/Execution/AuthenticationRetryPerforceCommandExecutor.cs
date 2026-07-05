using B4U.Perforce.Models;
using B4U.Perforce.Native;
using Serilog;

namespace B4U.Perforce.Execution;

internal sealed class AuthenticationRetryPerforceCommandExecutor : IPerforceCommandExecutor
{
    private readonly IPerforceCommandExecutor _inner;
    private readonly ILogger _logger;

    public AuthenticationRetryPerforceCommandExecutor(IPerforceCommandExecutor inner, ILogger logger)
    {
        _inner = inner;
        _logger = logger;
    }

    public bool TryCancel(Guid commandId) => _inner.TryCancel(commandId);

    public async Task<PerforceCommandResult> ExecuteAsync(
        PerforceCommandRequest request,
        CancellationToken cancellationToken = default)
    {
        int attempts = 0;
        PerforceCommandRequest currentRequest = request;

        while (true)
        {
            try
            {
                return await _inner.ExecuteAsync(currentRequest, cancellationToken).ConfigureAwait(false);
            }
            catch (PerforceException ex) when (CanRetryAuthentication(request, attempts, ex.Message))
            {
                _logger.Warning(
                    "Authentication failed for user {User}; requesting password (attempt {Attempt}/{MaxAttempts})",
                    currentRequest.Connection.User,
                    attempts + 1,
                    request.MaxAuthRetries);

                bool authenticated = await request.AuthenticateAsync!().ConfigureAwait(false);
                if (!authenticated)
                {
                    _logger.Information("User cancelled password prompt");
                    return new PerforceCommandResult
                    {
                        Success = false,
                        ErrorOutput = "User cancelled password prompt."
                    };
                }

                attempts++;
                _inner.ResetConnection(currentRequest.Connection);
                currentRequest = currentRequest with
                {
                    Connection = currentRequest.Connection with
                    {
                        Password = null
                    }
                };
                _logger.Information("Ticket-based authentication succeeded");
            }
            catch (PerforceException ex) when (IsPasswordError(ex.Message))
            {
                _logger.Error(
                    "Authentication failed and no callback available or max retries ({MaxRetries}) exceeded",
                    request.MaxAuthRetries);
                return new PerforceCommandResult
                {
                    Success = false,
                    ErrorOutput = $"Authentication failed (retries: {request.MaxAuthRetries})."
                };
            }
        }
    }

    private static bool CanRetryAuthentication(PerforceCommandRequest request, int attempts, string? message) =>
        request.AuthenticateAsync is not null
        && request.MaxAuthRetries > 0
        && attempts < request.MaxAuthRetries
        && IsPasswordError(message);

    private static bool IsPasswordError(string? response)
    {
        if (string.IsNullOrEmpty(response))
        {
            return false;
        }

        string[] lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        foreach (string line in lines)
        {
            if (line.Contains("Perforce password", StringComparison.OrdinalIgnoreCase)
                && (line.Contains("invalid", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("unset", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("missing", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("not set", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if ((line.Contains("P4PASSWD", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("P4PWD", StringComparison.OrdinalIgnoreCase))
                && (line.Contains("invalid", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("unset", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("missing", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("not set", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (line.Contains("Authentication required", StringComparison.OrdinalIgnoreCase)
                || line.Contains("Enter password", StringComparison.OrdinalIgnoreCase)
                || line.Equals("Password:", StringComparison.OrdinalIgnoreCase)
                || line.Equals("Password", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (line.Contains("your session has expired", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (line.Contains("password has expired", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
