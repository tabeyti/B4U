using B4U.Configuration;
using B4U.Services.Base;
using Serilog;
using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace B4U.Services;

/// <summary>
/// Validates B4U offline access keys signed by the release owner.
/// </summary>
public sealed class AccessKeyService : IAccessKeyService
{
    private const string TokenVersion = "B4U1";

    private const string PublicKeyPem = """
-----BEGIN PUBLIC KEY-----
MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEAx6uShkYqAnAP6YO89sQ6
edopK+Md9yBDvsECrKJ3yJWBjqXTMfTWVAkwyEm1OwHzJ7ffB082XdIebIYPsee1
nzqG7vctJ2QTylVeN5X2w/6BIOYvTwWM5WESCFQkAbOs9aw6w0PyW0Yy9hqqd38y
bHzjc8qHai0b2kRkXLi0dohfz7UOHkcF9ZH7e8I82ib1KI1FR0aCUmLrPaF90nBN
z9u3fcL/oa0FQEyFySApBXUDVg1e/yzHAMDQY/tjfjKaeQLgpdm0fyZ+osj1Z1Pd
JOTFT/+zWsv61SRQ1eSF7kUCxIH2OBDekTErEZ0NFWvJOn93X/GNm4vB20jS7oPa
JEkaQ6PBirhY356Hqe11ZuCUnTIslSmq64BU/KPfYIhqxMCwucH9MA/JR2IQPbAN
bQbJby5+b/RkD1eVfEdD3wSrBXuue+qwJbJvdDxXxyRy32Hl3KePAC+lGlRN+6id
VVC6V5SCYtgZ96Vf6qWoojpGeeQ5rlw37aEwwvSMTAylAgMBAAE=
-----END PUBLIC KEY-----
""";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly UserSettings _userSettings;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccessKeyService"/> class.
    /// </summary>
    public AccessKeyService(UserSettings userSettings, ILogger logger)
    {
        _userSettings = userSettings ?? throw new ArgumentNullException(nameof(userSettings));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public bool HasValidAccessKey()
    {
        string? token = _userSettings.AccessKey?.Token;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        return Validate(token).IsValid;
    }

    /// <inheritdoc />
    public AccessKeyValidationResult AcceptAccessKey(string accessKey)
    {
        AccessKeyValidationResult result = Validate(accessKey);
        if (!result.IsValid)
        {
            return result;
        }

        _userSettings.AccessKey.Token = Normalize(accessKey);
        _userSettings.AccessKey.Subject = result.Subject;
        _userSettings.AccessKey.ExpiresUtc = result.ExpiresUtc;
        _userSettings.AccessKey.AcceptedUtc = DateTimeOffset.UtcNow;
        _userSettings.Save();

        _logger.Information("Accepted B4U access key for {Subject}", result.Subject ?? "unknown subject");
        return result;
    }

    private static AccessKeyValidationResult Validate(string accessKey)
    {
        string normalized = Normalize(accessKey);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return Invalid("Enter an access key.");
        }

        string[] parts = normalized.Split('.');
        if (parts.Length != 3 || !parts[0].Equals(TokenVersion, StringComparison.Ordinal))
        {
            return Invalid("Access key format is not recognized.");
        }

        byte[] payloadBytes;
        byte[] signatureBytes;
        try
        {
            payloadBytes = DecodeBase64Url(parts[1]);
            signatureBytes = DecodeBase64Url(parts[2]);
        }
        catch (FormatException)
        {
            return Invalid("Access key contains invalid encoded data.");
        }

        byte[] signedBytes = Encoding.UTF8.GetBytes($"{parts[0]}.{parts[1]}");
        using RSA rsa = RSA.Create();
        rsa.ImportFromPem(PublicKeyPem);
        bool verified = rsa.VerifyData(signedBytes, signatureBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (!verified)
        {
            return Invalid("Access key signature is invalid.");
        }

        AccessKeyPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<AccessKeyPayload>(payloadBytes, SerializerOptions);
        }
        catch (JsonException)
        {
            return Invalid("Access key payload is invalid.");
        }

        if (payload == null || string.IsNullOrWhiteSpace(payload.Subject))
        {
            return Invalid("Access key is missing a subject.");
        }

        if (payload.ExpiresUtc.HasValue && payload.ExpiresUtc.Value < DateTimeOffset.UtcNow)
        {
            return Invalid("Access key has expired.");
        }

        return new AccessKeyValidationResult(true, "Access key accepted.", payload.Subject, payload.ExpiresUtc);
    }

    private static AccessKeyValidationResult Invalid(string message) =>
        new(false, message);

    private static string Normalize(string accessKey) =>
        accessKey.Trim().Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", string.Empty, StringComparison.Ordinal);

    private static byte[] DecodeBase64Url(string value)
    {
        string base64 = value.Replace('-', '+').Replace('_', '/');
        int padding = base64.Length % 4;
        if (padding > 0)
        {
            base64 = base64.PadRight(base64.Length + 4 - padding, '=');
        }

        return Convert.FromBase64String(base64);
    }

    private sealed class AccessKeyPayload
    {
        [JsonPropertyName("sub")]
        public string? Subject { get; set; }

        [JsonPropertyName("exp")]
        public DateTimeOffset? ExpiresUtc { get; set; }
    }
}
