using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

internal sealed class SwarmReviewFileService : ISwarmReviewFileService
{
    private readonly Serilog.ILogger _logger;
    private readonly ISwarmRequestContext _context;

    public SwarmReviewFileService(Serilog.ILogger logger, ISwarmRequestContext context)
    {
        _logger = logger;
        _context = context;
    }

    public async Task<SwarmFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return new SwarmFilesResult();

        try
        {
            var sb = new StringBuilder($"reviews/{reviewId}/files");
            bool hasParam = false;
            if (fromVersion.HasValue)
            {
                sb.Append(hasParam ? '&' : '?');
                sb.Append($"from={fromVersion.Value}");
                hasParam = true;
            }

            if (toVersion.HasValue)
            {
                sb.Append(hasParam ? '&' : '?');
                sb.Append($"to={toVersion.Value}");
            }

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, sb.ToString()).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review files {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return new SwarmFilesResult();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmFilesResponse? filesResponse = JsonSerializer.Deserialize<SwarmFilesResponse>(json, _context.JsonOptions);
            SwarmApiFileEntry[] files = filesResponse?.Data?.Files ?? filesResponse?.Files ?? [];

            return new SwarmFilesResult
            {
                Files = files,
                Limited = filesResponse?.Data?.Limited ?? filesResponse?.Limited ?? false
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review files {ReviewId}", reviewId);
            return new SwarmFilesResult();
        }
    }

    public async Task<List<string>> GetReviewFileReadByAsync(int reviewId)
    {
        IReadOnlyList<SwarmFileReadState> states = await GetReviewFileReadStatesAsync(reviewId).ConfigureAwait(false);
        string? user = _context.ResolvedAuthUser;
        if (string.IsNullOrWhiteSpace(user))
        {
            return new List<string>();
        }

        return states
            .Where(state => state.ReadBy?.ContainsKey(user) == true)
            .Select(state => state.DepotFile)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Cast<string>()
            .ToList();
    }

    public async Task<IReadOnlyList<SwarmFileReadState>> GetReviewFileReadStatesAsync(int reviewId)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return [];

        try
        {
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, $"reviews/{reviewId}/files/readby").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review file readby {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return [];
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmFileReadByResponse? readByResponse = JsonSerializer.Deserialize<SwarmFileReadByResponse>(json, _context.JsonOptions);
            return readByResponse?.Data?.FilesInfo ?? readByResponse?.FilesInfo ?? [];
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review file readby {ReviewId}", reviewId);
            return [];
        }
    }

    public Task<bool> MarkReviewFileReadAsync(int reviewId, string depotFile, int version, string digest) =>
        SetReviewFileReadStateAsync(reviewId, "read", depotFile, version, digest);

    public Task<bool> MarkReviewFileUnreadAsync(int reviewId, string depotFile, int version, string digest) =>
        SetReviewFileReadStateAsync(reviewId, "unread", depotFile, version, digest);

    private async Task<bool> SetReviewFileReadStateAsync(
        int reviewId,
        string state,
        string depotFile,
        int version,
        string digest)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            var body = new
            {
                version,
                depotFile,
                digest
            };
            string jsonPayload = JsonSerializer.Serialize(body, _context.JsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, $"reviews/{reviewId}/files/{state}", content).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            _logger.Warning(
                "Failed to mark Swarm review file {State} {ReviewId} {DepotFile}: {StatusCode}",
                state,
                reviewId,
                depotFile,
                response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error marking Swarm review file {State} {ReviewId} {DepotFile}", state, reviewId, depotFile);
            return false;
        }
    }
}
