using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace B4U.Tests;

internal sealed class SwarmApiProbe : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _captureDirectory;
    private readonly string _actorUser;

    public SwarmApiProbe(string swarmBaseUrl, string basicAuthValue, string captureDirectory, string actorUser)
    {
        _captureDirectory = captureDirectory;
        _actorUser = actorUser;
        Directory.CreateDirectory(_captureDirectory);

        _httpClient = new HttpClient
        {
            BaseAddress = new Uri($"{swarmBaseUrl.TrimEnd('/')}/api/v11/")
        };
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basicAuthValue);
    }

    public async Task<JsonDocument?> GetJsonAsync(string relativePath, string captureName)
    {
        using HttpResponseMessage response = await _httpClient.GetAsync(relativePath, TestContext.Current.CancellationToken).ConfigureAwait(false);
        string responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        await CaptureAsync(captureName, "GET", relativePath, (int)response.StatusCode, "application/json", null, responseBody).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        return JsonDocument.Parse(responseBody);
    }

    public async Task<JsonDocument?> PostJsonAsync(string relativePath, object payload, string captureName)
    {
        string requestBody = JsonSerializer.Serialize(payload);
        using var content = new StringContent(requestBody, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await _httpClient.PostAsync(relativePath, content, TestContext.Current.CancellationToken).ConfigureAwait(false);
        string responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        await CaptureAsync(captureName, "POST", relativePath, (int)response.StatusCode, "application/json", requestBody, responseBody).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        return JsonDocument.Parse(responseBody);
    }

    public async Task<JsonDocument?> PatchJsonAsync(string relativePath, object payload, string captureName)
    {
        string requestBody = JsonSerializer.Serialize(payload);
        using var content = new StringContent(requestBody, Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(HttpMethod.Patch, relativePath) { Content = content };
        using HttpResponseMessage response = await _httpClient.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
        string responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        await CaptureAsync(captureName, "PATCH", relativePath, (int)response.StatusCode, "application/json", requestBody, responseBody).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        return JsonDocument.Parse(responseBody);
    }

    public async Task<JsonDocument?> PostFormAsync(string relativePath, IReadOnlyDictionary<string, string> payload, string captureName)
    {
        using var content = new FormUrlEncodedContent(payload);
        string requestBody = await content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        using HttpResponseMessage response = await _httpClient.PostAsync(relativePath, content, TestContext.Current.CancellationToken).ConfigureAwait(false);
        string responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        await CaptureAsync(captureName, "POST", relativePath, (int)response.StatusCode, "application/x-www-form-urlencoded", requestBody, responseBody).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        return JsonDocument.Parse(responseBody);
    }

    public async Task CaptureAsync(
        string captureName,
        string method,
        string relativePath,
        int? statusCode,
        string requestContentType,
        string? requestBody,
        string? responseBody)
    {
        string safeName = captureName.Replace(' ', '-').Replace(':', '-');
        string fileName = $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmssfff}-{safeName}.json";
        string path = Path.Combine(_captureDirectory, fileName);

        using FileStream stream = File.Create(path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });

        writer.WriteStartObject();
        writer.WriteString("capturedAtUtc", DateTimeOffset.UtcNow);
        writer.WriteString("actorUser", _actorUser);
        writer.WriteString("method", method);
        writer.WriteString("relativePath", relativePath);
        if (statusCode.HasValue)
        {
            writer.WriteNumber("statusCode", statusCode.Value);
        }
        else
        {
            writer.WriteNull("statusCode");
        }

        writer.WriteString("requestContentType", requestContentType);
        writer.WriteString("requestBody", requestBody ?? string.Empty);
        writer.WriteString("responseBody", responseBody ?? string.Empty);

        writer.WritePropertyName("responseTopLevelKeys");
        writer.WriteStartArray();
        foreach (string key in GetTopLevelKeys(responseBody))
        {
            writer.WriteStringValue(key);
        }
        writer.WriteEndArray();

        writer.WriteEndObject();
        await writer.FlushAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }

    private static IReadOnlyList<string> GetTopLevelKeys(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return [];
            }

            List<string> keys = [];
            foreach (JsonProperty property in doc.RootElement.EnumerateObject())
            {
                keys.Add(property.Name);
            }

            return keys;
        }
        catch
        {
            return [];
        }
    }
}
