using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using B4U.Services.Base;

namespace B4U.Services.Tools;

public sealed class SwarmApiClient : ISwarmApiClient
{
    private const string CaptureDirectoryVariable = "B4U_DIAGNOSTIC_CAPTURE_DIR";
    private const string ReplayDirectoryVariable = "B4U_DIAGNOSTIC_REPLAY_DIR";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly object _diagnosticSync = new();
    private readonly ISwarmCommandLogService _commandLog;
    private readonly HttpClient _httpClient;
    private readonly string? _captureDirectory;
    private readonly IReadOnlyList<string> _replayFiles;
    private int _captureSequence;
    private int _replaySequence;

    public SwarmApiClient(ISwarmCommandLogService commandLog)
    {
        _commandLog = commandLog;
        _httpClient = new HttpClient();

        string? captureRoot = Environment.GetEnvironmentVariable(CaptureDirectoryVariable);
        if (!string.IsNullOrWhiteSpace(captureRoot))
        {
            _captureDirectory = Path.Combine(Path.GetFullPath(captureRoot), "swarm");
            Directory.CreateDirectory(_captureDirectory);
        }

        string? replayRoot = Environment.GetEnvironmentVariable(ReplayDirectoryVariable);
        if (!string.IsNullOrWhiteSpace(replayRoot))
        {
            string replayDirectory = Path.Combine(Path.GetFullPath(replayRoot), "swarm");
            _replayFiles = Directory.Exists(replayDirectory)
                ? Directory.GetFiles(replayDirectory, "*.json", SearchOption.TopDirectoryOnly)
                    .OrderBy(static x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList()
                : [];
        }
        else
        {
            _replayFiles = [];
        }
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
            if (_replayFiles.Count > 0)
            {
                DiagnosticSwarmEntry replayEntry = ReadReplayEntry(method.Method, requestPath);
                stopwatch.Stop();
                _commandLog.RecordRequestComplete(
                    logId,
                    replayEntry.Response.StatusCode,
                    stopwatch.ElapsedMilliseconds,
                    replayEntry.Response.Body,
                    replayEntry.Response.ErrorMessage);

                return replayEntry.Response.ToHttpResponseMessage();
            }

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
            Capture(method.Method, requestPath, serverUrl, swarmApiVersion, response, responseBody, null);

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
            Capture(method.Method, requestPath, serverUrl, swarmApiVersion, null, null, ex.Message);
            throw;
        }
    }

    private DiagnosticSwarmEntry ReadReplayEntry(string method, string requestPath)
    {
        DiagnosticSwarmEntry entry;
        lock (_diagnosticSync)
        {
            if (_replaySequence >= _replayFiles.Count)
            {
                throw new InvalidOperationException($"Swarm diagnostic replay is exhausted before {method} {requestPath}.");
            }

            string file = _replayFiles[_replaySequence++];
            string json = File.ReadAllText(file);
            entry = JsonSerializer.Deserialize<DiagnosticSwarmEntry>(json, JsonOptions)
                ?? throw new InvalidOperationException($"Invalid Swarm diagnostic replay entry: {file}");
        }

        if (!string.Equals(entry.Request.HttpMethod, method, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(entry.Request.RequestPath, requestPath, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Swarm diagnostic replay mismatch. Expected {entry.Request.HttpMethod} {entry.Request.RequestPath}, got {method} {requestPath}.");
        }

        return entry;
    }

    private void Capture(
        string method,
        string requestPath,
        string serverUrl,
        string swarmApiVersion,
        HttpResponseMessage? response,
        string? responseBody,
        string? errorMessage)
    {
        if (_captureDirectory == null)
        {
            return;
        }

        try
        {
            int sequence = Interlocked.Increment(ref _captureSequence);
            var entry = new DiagnosticSwarmEntry
            {
                Sequence = sequence,
                CapturedAtUtc = DateTime.UtcNow,
                Request = new DiagnosticSwarmRequest
                {
                    HttpMethod = method,
                    RequestPath = requestPath,
                    ServerUrl = serverUrl,
                    ApiVersion = swarmApiVersion
                },
                Response = new DiagnosticSwarmResponse
                {
                    StatusCode = response == null ? null : (int)response.StatusCode,
                    ReasonPhrase = response?.ReasonPhrase,
                    Body = responseBody,
                    ContentType = response?.Content.Headers.ContentType?.MediaType,
                    ErrorMessage = errorMessage
                }
            };

            string safeMethod = MakeSafeFileName(method);
            string path = Path.Combine(_captureDirectory, $"{sequence:D6}-{safeMethod}.json");
            string json = JsonSerializer.Serialize(entry, JsonOptions);
            File.WriteAllText(path, json);
        }
        catch
        {
            // Diagnostic capture must never break the real Swarm operation.
        }
    }

    private static string MakeSafeFileName(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        var chars = new char[value.Length];
        for (int i = 0; i < value.Length; i++)
        {
            chars[i] = invalid.Contains(value[i]) ? '_' : value[i];
        }

        return new string(chars);
    }
}

internal sealed record DiagnosticSwarmEntry
{
    public int Sequence { get; init; }
    public DateTime CapturedAtUtc { get; init; }
    public DiagnosticSwarmRequest Request { get; init; } = new();
    public DiagnosticSwarmResponse Response { get; init; } = new();
}

internal sealed record DiagnosticSwarmRequest
{
    public string HttpMethod { get; init; } = string.Empty;
    public string RequestPath { get; init; } = string.Empty;
    public string ServerUrl { get; init; } = string.Empty;
    public string ApiVersion { get; init; } = string.Empty;
}

internal sealed record DiagnosticSwarmResponse
{
    public int? StatusCode { get; init; }
    public string? ReasonPhrase { get; init; }
    public string? Body { get; init; }
    public string? ContentType { get; init; }
    public string? ErrorMessage { get; init; }

    public HttpResponseMessage ToHttpResponseMessage()
    {
        var response = new HttpResponseMessage(
            StatusCode.HasValue
                ? (System.Net.HttpStatusCode)StatusCode.Value
                : System.Net.HttpStatusCode.InternalServerError)
        {
            ReasonPhrase = ReasonPhrase
        };

        if (Body != null)
        {
            response.Content = new StringContent(
                Body,
                Encoding.UTF8,
                string.IsNullOrWhiteSpace(ContentType) ? "application/json" : ContentType);
        }

        return response;
    }
}
