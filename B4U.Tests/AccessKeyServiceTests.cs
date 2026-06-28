using B4U.Configuration;
using B4U.Services;
using Serilog;
using System;
using System.IO;

namespace B4U.Tests;

public sealed class AccessKeyServiceTests
{
    private const string ValidAccessKey =
        "B4U1.eyJzdWIiOiJ0ZXN0QGV4YW1wbGUuY29tIiwiZXhwIjoiMjA5OS0wMS0wMVQwMDowMDowMCswMDowMCJ9.Gjf9yoGbDN_W1HaZtm_rkySIoov_mSFr3rmNLgnw-rSYZ-8_lSbv292MNHOwETJvWY6X0Smh17y2RMbzwSf0mgVDCZ5532NRYfwDffesbiLZZGlmzf1hvTb5Vz6J5mkh7mQTRAENOz5pE8KeOWP1kYtYQ1co4BlOevmTom3e90-ciePBC5NvKUK-38lHuRPe7tQx4VODrAqzo-rXsnZ_TZhL0qLao3KzE1d8je0y_F2oSWk8_DnLms5EttShiTZ-5SjM7Sxq23MmulKLyZHqrK65xm2Sc91ZqV13PeaqbkQ-kuAqvutO4GjgkKy4FDqEDiBbZYXDC1i1gcoqjcB35Qjp6tA-PtohqSE6RNQ1WXAYKNc4PJuBYOlF-GWWpJzleovnYNm9nzPWCjvXlK8a4GK-YL27X2w_GH_IVeEvjM3fH15mcgSz3l7ElzbahjRn6eXIH31Qr7c7GeQXMx1mJMdoi9rcjqlxetXXUCOJFfaxFel5fvKzIKNWvQM3EpaO";

    [Fact]
    public void HasValidAccessKey_ReturnsFalse_WhenTokenMissing()
    {
        using TemporarySettings settings = TemporarySettings.Create();
        var service = new AccessKeyService(settings.UserSettings, CreateLogger());

        Assert.False(service.HasValidAccessKey());
    }

    [Fact]
    public void AcceptAccessKey_PersistsValidSignedToken()
    {
        using TemporarySettings settings = TemporarySettings.Create();
        var service = new AccessKeyService(settings.UserSettings, CreateLogger());

        var result = service.AcceptAccessKey(ValidAccessKey);

        Assert.True(result.IsValid);
        Assert.Equal("test@example.com", result.Subject);
        Assert.True(service.HasValidAccessKey());
        Assert.Equal(ValidAccessKey, settings.UserSettings.AccessKey.Token);
        Assert.Equal("test@example.com", settings.UserSettings.AccessKey.Subject);
        Assert.NotNull(settings.UserSettings.AccessKey.AcceptedUtc);
    }

    [Fact]
    public void AcceptAccessKey_RejectsTamperedToken()
    {
        using TemporarySettings settings = TemporarySettings.Create();
        var service = new AccessKeyService(settings.UserSettings, CreateLogger());
        string tampered = $"{ValidAccessKey[..^1]}A";

        var result = service.AcceptAccessKey(tampered);

        Assert.False(result.IsValid);
        Assert.False(service.HasValidAccessKey());
    }

    private static ILogger CreateLogger() =>
        new LoggerConfiguration().CreateLogger();

    private sealed class TemporarySettings : IDisposable
    {
        private TemporarySettings(string path)
        {
            Path = path;
            UserSettings = new UserSettings(path);
        }

        public string Path { get; }

        public UserSettings UserSettings { get; }

        public static TemporarySettings Create()
        {
            string path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"b4u-access-key-test-{Guid.NewGuid():N}.json");
            File.WriteAllText(path, "{}");
            return new TemporarySettings(path);
        }

        public void Dispose()
        {
            if (File.Exists(Path))
            {
                File.Delete(Path);
            }
        }
    }
}
