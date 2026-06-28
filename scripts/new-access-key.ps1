param(
    [Parameter(Mandatory = $true)]
    [string] $Subject,

    [DateTimeOffset] $ExpiresUtc = [DateTimeOffset]::UtcNow.AddYears(1),

    [string] $PrivateKeyPath = ".scratch\access-keys\b4u-access-private.pem"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$resolvedPrivateKeyPath = if ([System.IO.Path]::IsPathRooted($PrivateKeyPath)) {
    $PrivateKeyPath
}
else {
    Join-Path $repoRoot $PrivateKeyPath
}

if (-not (Test-Path -LiteralPath $resolvedPrivateKeyPath)) {
    throw "Private key not found: $resolvedPrivateKeyPath"
}

$issuerDir = Join-Path $repoRoot ".scratch\access-key-issuer"
New-Item -ItemType Directory -Force -Path $issuerDir | Out-Null

$projectPath = Join-Path $issuerDir "AccessKeyIssuer.csproj"
$programPath = Join-Path $issuerDir "Program.cs"

@'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
'@ | Set-Content -LiteralPath $projectPath

@'
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

if (args.Length != 3)
{
    throw new ArgumentException("Usage: <private-key-path> <subject> <expires-utc>");
}

static string Base64UrlEncode(byte[] bytes)
{
    return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

string privateKeyPath = args[0];
string subject = args[1];
DateTimeOffset expiresUtc = DateTimeOffset.Parse(args[2]).ToUniversalTime();

var payload = new
{
    sub = subject,
    exp = expiresUtc
};

byte[] payloadBytes = JsonSerializer.SerializeToUtf8Bytes(payload, new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
});

string payloadPart = Base64UrlEncode(payloadBytes);
string signedText = $"B4U1.{payloadPart}";
byte[] signedBytes = Encoding.UTF8.GetBytes(signedText);

using RSA rsa = RSA.Create();
rsa.ImportFromPem(File.ReadAllText(privateKeyPath));
byte[] signature = rsa.SignData(signedBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

Console.WriteLine($"{signedText}.{Base64UrlEncode(signature)}");
'@ | Set-Content -LiteralPath $programPath

$expiresText = $ExpiresUtc.ToUniversalTime().ToString("O")
dotnet run --project $projectPath -- $resolvedPrivateKeyPath $Subject $expiresText
