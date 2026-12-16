using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using B4U.Models.CodeReview;

namespace B4U.Controls;

/// <summary>
/// Image control that renders Swarm reaction emoji from emoji-datasource Apple PNG assets.
/// </summary>
public sealed class EmojiImage : Image
{
    public static readonly StyledProperty<string> EmojiProperty =
        AvaloniaProperty.Register<EmojiImage, string>(nameof(Emoji), string.Empty);

    private static readonly HttpClient HttpClient = new();
    private static readonly ConcurrentDictionary<string, Task<Bitmap?>> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string DiskCacheDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "B4U",
        "emoji-cache",
        "apple-64");
    private CancellationTokenSource? _loadCancellation;

    public string Emoji
    {
        get => GetValue(EmojiProperty);
        set => SetValue(EmojiProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == EmojiProperty)
        {
            _ = LoadEmojiAsync(Emoji);
        }
    }

    private async Task LoadEmojiAsync(string emoji)
    {
        _loadCancellation?.Cancel();
        _loadCancellation?.Dispose();
        _loadCancellation = new CancellationTokenSource();
        CancellationToken cancellationToken = _loadCancellation.Token;

        Source = null;

        string imageCode = emoji.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(imageCode))
        {
            return;
        }

        Task<Bitmap?> loadTask = Cache.GetOrAdd(imageCode, static code => FetchBitmapAsync(code));
        Bitmap? bitmap = await loadTask.ConfigureAwait(false);
        if (bitmap == null || cancellationToken.IsCancellationRequested)
        {
            Cache.TryRemove(imageCode, out _);
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                Source = bitmap;
            }
        });
    }

    private static async Task<Bitmap?> FetchBitmapAsync(string imageCode)
    {
        try
        {
            string cachePath = GetCachePath(imageCode);
            if (File.Exists(cachePath))
            {
                byte[] cachedBytes = await File.ReadAllBytesAsync(cachePath).ConfigureAwait(false);
                using MemoryStream cached = new(cachedBytes);
                return new Bitmap(cached);
            }

            string url = ReactionEmojis.ToImageUrl(imageCode);
            using HttpResponseMessage response = await HttpClient.GetAsync(url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using MemoryStream copy = new();
            await stream.CopyToAsync(copy).ConfigureAwait(false);
            byte[] bytes = copy.ToArray();
            await WriteCacheFileAsync(cachePath, bytes).ConfigureAwait(false);

            copy.Position = 0;
            return new Bitmap(copy);
        }
        catch
        {
            return null;
        }
    }

    private static string GetCachePath(string imageCode)
    {
        foreach (char c in imageCode)
        {
            if (!Uri.IsHexDigit(c) && c != '-')
            {
                throw new InvalidOperationException($"Invalid emoji image code: {imageCode}");
            }
        }

        return Path.Combine(DiskCacheDirectory, $"{imageCode}.png");
    }

    private static async Task WriteCacheFileAsync(string cachePath, byte[] bytes)
    {
        Directory.CreateDirectory(DiskCacheDirectory);

        string tempPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(tempPath, bytes).ConfigureAwait(false);

        if (File.Exists(cachePath))
        {
            File.Delete(tempPath);
            return;
        }

        try
        {
            File.Move(tempPath, cachePath);
        }
        catch (IOException) when (File.Exists(cachePath))
        {
            File.Delete(tempPath);
        }
    }
}
