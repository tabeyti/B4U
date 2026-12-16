using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

internal interface ISwarmRequestContext : ISwarmConnectionState
{
    JsonSerializerOptions JsonOptions { get; }

    string? ResolvedAuthUser { get; }

    ConcurrentDictionary<string, (SwarmReviewStatus? status, DateTime expiry)> StatusCache { get; }

    TimeSpan CacheExpiration { get; }

    Task<HttpResponseMessage> SendAsync(HttpMethod method, string requestPath, HttpContent? content = null);
}
