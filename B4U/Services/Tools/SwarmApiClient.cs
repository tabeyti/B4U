using System;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using B4U.Services.Base;

namespace B4U.Services.Tools;

public sealed class SwarmApiClient : ISwarmApiClient
{
    private readonly ISwarmCommandLogService _commandLog;
    private readonly HttpClient _httpClient;

    public SwarmApiClient(ISwarmCommandLogService commandLog)
    {
        _commandLog = commandLog;
        _httpClient = new HttpClient();
    }

    public async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string requestPath,
        string serverUrl,
        string swarmApiVersion,
        string apiBaseUrl,
        AuthenticationHeaderValue? authorizationHeader,
        HttpContent? content = null)
    {
        if (string.IsNullOrWhiteSpace(apiBaseUrl))
        {
            throw new InvalidOperationException("Swarm API base URL is not configured.");
        }

        Guid logId = _commandLog.RecordRequestStart(method.Method, requestPath, serverUrl, swarmApiVersion);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var request = new HttpRequestMessage(method, new Uri(new Uri(apiBaseUrl), requestPath))
            {
                Content = content
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (authorizationHeader != null)
            {
                request.Headers.Authorization = authorizationHeader;
            }

            HttpResponseMessage response = await _httpClient.SendAsync(request).ConfigureAwait(false);
            stopwatch.Stop();

            string? responseBody = null;
            try
            {
                responseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
            catch
            {
                // Best-effort capture; don't fail the real operation.
            }

            _commandLog.RecordRequestComplete(logId, (int)response.StatusCode, stopwatch.ElapsedMilliseconds, responseBody, null);

            if (responseBody != null)
            {
                response.Content = new StringContent(responseBody, Encoding.UTF8, "application/json");
            }

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _commandLog.RecordRequestComplete(logId, null, stopwatch.ElapsedMilliseconds, null, ex.Message);
            throw;
        }
    }
}
