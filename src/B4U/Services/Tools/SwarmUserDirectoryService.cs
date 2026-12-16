using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

internal sealed class SwarmUserDirectoryService : ISwarmDirectoryService
{
    private readonly Serilog.ILogger _logger;
    private readonly ISwarmRequestContext _context;

    public SwarmUserDirectoryService(Serilog.ILogger logger, ISwarmRequestContext context)
    {
        _logger = logger;
        _context = context;
    }

    public async Task<List<string>> GetProjectsAsync()
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return new List<string>();

        try
        {
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, "projects").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return new List<string>();

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmProjectsResponse? projectsResponse = JsonSerializer.Deserialize<SwarmProjectsResponse>(json, _context.JsonOptions);

            return projectsResponse?.Projects?.Select(p => p.Id).ToList() ?? new List<string>();
        }
        catch (Exception ex)
        {
            _logger.Error("Error getting Swarm projects", ex);
            return new List<string>();
        }
    }

    public async Task<List<string>> GetGroupsAsync()
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return new List<string>();

        try
        {
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, "groups").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return new List<string>();

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmGroupsResponse? groupsResponse = JsonSerializer.Deserialize<SwarmGroupsResponse>(json, _context.JsonOptions);

            return groupsResponse?.Groups?.Select(g => g.Id).ToList() ?? new List<string>();
        }
        catch (Exception ex)
        {
            _logger.Error("Error getting Swarm groups", ex);
            return new List<string>();
        }
    }

    public async Task<SwarmUserInfo?> GetUserInfoAsync(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return null;
        }

        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured)
        {
            return null;
        }

        try
        {
            string encodedUser = Uri.EscapeDataString(username);
            string requestPath = $"users/{encodedUser}?fields[]=avatar&fields[]=User&fields[]=FullName&fields[]=Email";

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Debug("Swarm users API returned {StatusCode} for user {Username}", response.StatusCode, username);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmUserInfoResponse? envelope = JsonSerializer.Deserialize<SwarmUserInfoResponse>(json, _context.JsonOptions);
            List<SwarmUserInfo>? users = envelope?.Data?.Users ?? envelope?.Users;
            return users?.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to get Swarm user info for {Username}", username);
            return null;
        }
    }
}
