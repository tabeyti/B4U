using System.Text.Json;
using B4U.Core.Extensions;
using B4U.Perforce.Records;

namespace B4U.Perforce;

/// <summary>
/// Perforce property and Swarm URL extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Gets a Perforce property value by name.
    /// </summary>
    public static async Task<string?> GetPropertyValueAsync(this PerforceService svc, string propertyName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(propertyName))
        {
            return null;
        }

        string? output = await svc.RunAsync("property", ["-l", "-n", propertyName]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.TryDeserialize(svc.SerializerOptions, out PropertyRecord? propertyRecord) && propertyRecord != null)
            {
                if (string.IsNullOrWhiteSpace(propertyRecord.Name)
                    || string.Equals(propertyRecord.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(propertyRecord.Value))
                    {
                        return propertyRecord.Value.Trim();
                    }
                }
            }

            if (line.TryDeserialize(svc.SerializerOptions, out ExceptionRecord? exceptionRecord)
                && !string.IsNullOrWhiteSpace(exceptionRecord?.Message))
            {
                svc.Logger.Debug("p4 property lookup for {PropertyName} returned: {Message}", propertyName, exceptionRecord.Message);
            }

            if (line.TryDeserialize(svc.SerializerOptions, out JsonElement element)
                && element.ValueKind == JsonValueKind.Object
                && element.TryGetProperty("data", out JsonElement dataProperty)
                && dataProperty.ValueKind == JsonValueKind.String)
            {
                string? parsedFromData = TryExtractPropertyValueFromData(
                    dataProperty.GetString() ?? string.Empty,
                    propertyName);
                if (!string.IsNullOrWhiteSpace(parsedFromData))
                {
                    return parsedFromData;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves the Swarm URL using the same property lookup order as P4V:
    /// <c>P4.Swarm.URL.&lt;serverId&gt;</c> then <c>P4.Swarm.URL</c>.
    /// </summary>
    public static async Task<string?> GetSwarmUrlAsync(this PerforceService svc, CancellationToken cancellationToken = default)
    {
        InfoRecord? info = await svc.GetInfo().ConfigureAwait(false);
        string? serverId = info?.ServerId;

        if (!string.IsNullOrWhiteSpace(serverId))
        {
            string? serverSpecific = await svc.GetPropertyValueAsync($"P4.Swarm.URL.{serverId}", cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(serverSpecific))
            {
                return serverSpecific;
            }
        }

        return await svc.GetPropertyValueAsync("P4.Swarm.URL", cancellationToken).ConfigureAwait(false);
    }

    private static string? TryExtractPropertyValueFromData(string data, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return null;
        }

        string trimmed = data.Trim();
        if (!trimmed.Contains('=', StringComparison.Ordinal))
        {
            return null;
        }

        string[] parts = trimmed.Split('=', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
        {
            return null;
        }

        string key = parts[0];
        string value = parts[1];
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (string.Equals(key, propertyName, StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        return null;
    }
}
