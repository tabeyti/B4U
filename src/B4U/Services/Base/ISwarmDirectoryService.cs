using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.Swarm;

namespace B4U.Services.Base;

/// <summary>
/// Reads Swarm project, group, and user directory information.
/// </summary>
public interface ISwarmDirectoryService
{
    /// <summary>
    /// Gets Swarm projects available to the user.
    /// </summary>
    Task<List<string>> GetProjectsAsync();

    /// <summary>
    /// Gets Swarm groups available to the user.
    /// </summary>
    Task<List<string>> GetGroupsAsync();

    /// <summary>
    /// Gets user info, including avatar URL, from the Swarm users API.
    /// </summary>
    Task<SwarmUserInfo?> GetUserInfoAsync(string username);
}
