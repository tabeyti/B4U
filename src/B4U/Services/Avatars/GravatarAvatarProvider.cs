using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Avatars;

/// <summary>
/// Avatar provider that fetches user avatars from Gravatar.
/// Uses MD5 hash of email address to construct Gravatar URLs.
/// </summary>
public class GravatarAvatarProvider : IUserAvatarProvider
{
    private const string GravatarBaseUrl = "https://www.gravatar.com/avatar/";
    private const string DefaultRating = "g";
    private const string DefaultType = "404"; // Return 404 if no avatar found

    private readonly ILogger _logger;
    private readonly HttpClient _httpClient;

    public string ProviderId => "gravatar";
    public string DisplayName => "Gravatar";
    public int Priority => 100;
    public bool IsEnabled => true;

    public GravatarAvatarProvider(ILogger logger, HttpClient httpClient)
    {
        _logger = logger;
        _httpClient = httpClient;
    }

    public async Task<Bitmap?> GetAvatarAsync(
        string? email,
        string? username,
        int size = 64,
        CancellationToken cancellationToken = default)
    {
        string? url = GetAvatarUrl(email, username, size);
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(url, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.Debug(
                    "Gravatar returned {StatusCode} for email hash, no avatar available",
                    response.StatusCode);
                return null;
            }

            await using Stream stream = await response.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false);

            return new Bitmap(stream);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to fetch Gravatar avatar");
            return null;
        }
    }

    public string? GetAvatarUrl(string? email, string? username, int size = 64)
    {
        // Gravatar requires an email address
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        string hash = ComputeMd5Hash(email.Trim().ToLowerInvariant());
        return $"{GravatarBaseUrl}{hash}?s={size}&d={DefaultType}&r={DefaultRating}";
    }

    private static string ComputeMd5Hash(string input)
    {
        byte[] inputBytes = Encoding.UTF8.GetBytes(input);
        byte[] hashBytes = MD5.HashData(inputBytes);

        StringBuilder sb = new(hashBytes.Length * 2);
        foreach (byte b in hashBytes)
        {
            sb.Append(b.ToString("x2"));
        }

        return sb.ToString();
    }
}
