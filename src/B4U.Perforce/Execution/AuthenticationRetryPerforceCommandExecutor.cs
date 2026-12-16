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
                PerforceCommandResult result = await _inner.ExecuteAsync(currentRequest, cancellationToken).ConfigureAwait(false);
                if (!IsPasswordFailureResult(result))
                {
                    return result;
                }

                if (CanRetryAuthentication(request, attempts, result.ErrorOutput))
                {
                    bool authenticated = await AuthenticateAsync(request, currentRequest, attempts, cancellationToken)
                        .ConfigureAwait(false);
                    if (!authenticated)
                    {
                        return CreateUserCancelledResult();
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
                    continue;
                }

                _logger.Error(
                    "Authentication failed and no callback available or max retries ({MaxRetries}) exceeded",
                    request.MaxAuthRetries);
                return new PerforceCommandResult
                {
                    Success = false,
                    ErrorOutput = $"Authentication failed (retries: {request.MaxAuthRetries})."
                };
            }
            catch (PerforceException ex) when (CanRetryAuthentication(request, attempts, ex.Message))
            {
                bool authenticated = await AuthenticateAsync(request, currentRequest, attempts, cancellationToken)
                    .ConfigureAwait(false);
                if (!authenticated)
                {
                    return CreateUserCancelledResult();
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
            }
            catch (PerforceException ex) when (PerforceAuthenticationErrorClassifier.IsAuthenticationError(ex.Message))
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

    private async Task<bool> AuthenticateAsync(
        PerforceCommandRequest request,
        PerforceCommandRequest currentRequest,
        int attempts,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _logger.Warning(
            "Authentication failed for user {User}; requesting password (attempt {Attempt}/{MaxAttempts})",
            currentRequest.Connection.User,
            attempts + 1,
            request.MaxAuthRetries);

        bool authenticated = await request.AuthenticateAsync!().ConfigureAwait(false);
        if (!authenticated)
        {
            _logger.Information("User cancelled password prompt");
            return false;
        }

        _logger.Information("Ticket-based authentication succeeded");
        return true;
    }

    private static bool CanRetryAuthentication(PerforceCommandRequest request, int attempts, string? message) =>
        request.AuthenticateAsync is not null
        && request.MaxAuthRetries > 0
        && attempts < request.MaxAuthRetries
        && PerforceAuthenticationErrorClassifier.IsAuthenticationError(message);

    private static bool IsPasswordFailureResult(PerforceCommandResult result) =>
        !result.Success && PerforceAuthenticationErrorClassifier.IsAuthenticationError(result.ErrorOutput);

    private static PerforceCommandResult CreateUserCancelledResult() =>
        new()
        {
            Success = false,
            ErrorOutput = "User cancelled password prompt."
        };

}
