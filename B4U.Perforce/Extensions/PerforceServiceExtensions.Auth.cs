using System.Text.Json;
using B4U.Perforce.Records;

namespace B4U.Perforce;

/// <summary>
/// Authentication and connection-related Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Perform p4 login with the provided password using ticket-based authentication.
    /// This is the proper way to authenticate - creates a ticket that P4 API will use automatically.
    /// </summary>
    /// <param name="svc">The PerforceService instance</param>
    /// <param name="password">The password to use for login</param>
    /// <returns>True if login succeeded, false otherwise</returns>
    public static async Task<bool> LoginAsync(this PerforceService svc, string password)
    {
        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
        {
            svc.Logger.Warning("Cannot login: Port, User, or Client not configured");
            return false;
        }

        try
        {
            svc.Logger.Information("Attempting p4 login for user {User}", svc.User);

            // Call p4 login with input callback that provides password
            IReadOnlyList<JsonElement> result = await svc.RunWithInputAsync(
                "login",
                Array.Empty<string>(),
                () => password).ConfigureAwait(false);

            bool success = result.Count > 0;
            if (success)
            {
                svc.Logger.Information("p4 login successful - ticket created");
            }
            else
            {
                svc.Logger.Warning("p4 login returned no results");
            }

            return success;
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "p4 login failed");
            return false;
        }
    }

    /// <summary>
    /// Gets the current Perforce login ticket for the active user from the local ticket file.
    /// This avoids interactive prompts.
    /// </summary>
    public static async Task<string?> GetLoginTicketAsync(this PerforceService svc, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
        {
            svc.Logger.Warning("Cannot get login ticket: Port, User, or Client not configured");
            return null;
        }

        try
        {
            var attemptedPorts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                svc.Port!
            };

            if (svc.ConnectionPool.TryGetExistingTicket(
                svc.Port!,
                svc.User!,
                out string? ticket,
                out string? primaryDiagnostic))
            {
                if (!string.IsNullOrWhiteSpace(ticket))
                {
                    return ticket.Trim();
                }
            }

            if (!string.IsNullOrWhiteSpace(primaryDiagnostic))
            {
                svc.Logger.Debug(
                    "Perforce ticket lookup failed for primary key. Port={Port} User={User} Diagnostic={Diagnostic}",
                    svc.Port,
                    svc.User,
                    primaryDiagnostic);
            }

            InfoRecord? info = await svc.GetInfo().ConfigureAwait(false);
            string? serverId = info?.ServerId;
            if (!string.IsNullOrWhiteSpace(serverId))
            {
                string localhostServerIdPort = $"localhost:{serverId}";
                _ = attemptedPorts.Add(localhostServerIdPort);
                if (svc.ConnectionPool.TryGetExistingTicket(
                    localhostServerIdPort,
                    svc.User!,
                    out ticket,
                    out string? secondaryDiagnostic))
                {
                    if (!string.IsNullOrWhiteSpace(ticket))
                    {
                        return ticket.Trim();
                    }
                }

                if (!string.IsNullOrWhiteSpace(secondaryDiagnostic))
                {
                    svc.Logger.Debug(
                        "Perforce ticket lookup failed for serverId key. Port={Port} User={User} Diagnostic={Diagnostic}",
                        localhostServerIdPort,
                        svc.User,
                        secondaryDiagnostic);
                }
            }

            string? serverCluster = info?.ServerCluster;
            if (!string.IsNullOrWhiteSpace(serverCluster))
            {
                string clusterPortToken = serverCluster.Contains(':', StringComparison.Ordinal)
                    ? serverCluster
                    : $"localhost:{serverCluster}";

                if (attemptedPorts.Add(clusterPortToken))
                {
                    if (svc.ConnectionPool.TryGetExistingTicket(
                        clusterPortToken,
                        svc.User!,
                        out ticket,
                        out string? clusterDiagnostic))
                    {
                        if (!string.IsNullOrWhiteSpace(ticket))
                        {
                            return ticket.Trim();
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(clusterDiagnostic))
                    {
                        svc.Logger.Debug(
                            "Perforce ticket lookup failed for serverCluster key. Port={Port} User={User} Diagnostic={Diagnostic}",
                            clusterPortToken,
                            svc.User,
                            clusterDiagnostic);
                    }
                }
            }

            svc.Logger.Warning(
                "No local Perforce ticket found for user {User}. Tried keys: {AttemptedKeys}",
                svc.User,
                string.Join(", ", attemptedPorts));
        }
        catch (Exception ex)
        {
            svc.Logger.Warning(ex, "Failed to retrieve local Perforce ticket for user {User}", svc.User);
        }

        return null;
    }

    public static async Task<InfoRecord?> GetInfo(this PerforceService svc)
    {
        var output = string.Empty;
        try
        {
            output = await svc.RunAsync("info").ConfigureAwait(false) ?? string.Empty;
            if (string.IsNullOrEmpty(output)) return null;

            return JsonSerializer.Deserialize<InfoRecord>(output, svc.SerializerOptions);
        }
        catch
        {
            svc.Logger.Error("Unable to retrieve P4 server info. Please ensure you are logged into P4 and restart the application.");
            return null;
        }
    }
}
