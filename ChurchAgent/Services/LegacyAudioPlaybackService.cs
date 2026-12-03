using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace ChurchAgent;

public sealed class LegacyAudioPlaybackService(IHttpClientFactory httpClientFactory, ILogger<LegacyAudioPlaybackService> logger)
{
    private const long MaxAudioBytes = 64 * 1024 * 1024;
    private const long MaxConvertedBytes = 128 * 1024 * 1024;
    private static readonly TimeSpan ConversionTimeout = TimeSpan.FromMinutes(3);
    private static readonly SemaphoreSlim ConversionSlots = new(1, 1);

    public static bool IsSupportedSource(string? source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri) && IsSupportedSource(uri);

    public async Task<string> ConvertToMp3Async(string source, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(source, UriKind.Absolute, out var sourceUri) || !IsSupportedSource(sourceUri))
            throw new ArgumentException("Unsupported legacy audio source.", nameof(source));

        var audioUri = PreferHttps(sourceUri);
        if (audioUri.AbsolutePath.EndsWith(".ram", StringComparison.OrdinalIgnoreCase))
            audioUri = await ResolvePlaylistAsync(audioUri, cancellationToken);

        var inputPath = Path.Combine(Path.GetTempPath(), $"church-audio-{Guid.NewGuid():N}{Path.GetExtension(audioUri.AbsolutePath)}");
        var outputPath = Path.Combine(Path.GetTempPath(), $"church-audio-{Guid.NewGuid():N}.mp3");
        var converted = false;

        try
        {
            await DownloadAsync(audioUri, inputPath, cancellationToken);
            await ConversionSlots.WaitAsync(cancellationToken);
            try
            {
                await RunFfmpegAsync(inputPath, outputPath, cancellationToken);
            }
            finally
            {
                ConversionSlots.Release();
            }

            if (!File.Exists(outputPath) || new FileInfo(outputPath).Length == 0 || new FileInfo(outputPath).Length > MaxConvertedBytes)
                throw new InvalidDataException("The legacy recording could not be converted within the supported size limits.");

            converted = true;
            return outputPath;
        }
        finally
        {
            File.Delete(inputPath);
            if (!converted)
                File.Delete(outputPath);
        }
    }

    private async Task<Uri> ResolvePlaylistAsync(Uri playlistUri, CancellationToken cancellationToken)
    {
        using var response = await GetResponseAsync(playlistUri, cancellationToken);
        if (response.Content.Headers.ContentLength is > 4096)
            throw new InvalidDataException("The audio playlist is too large.");

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var contents = new MemoryStream();
        var buffer = new byte[1024];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (contents.Length + read > 4096)
                throw new InvalidDataException("The audio playlist is too large.");
            contents.Write(buffer, 0, read);
        }

        var target = Encoding.UTF8.GetString(contents.ToArray()).Trim().Trim('\uFEFF');
        if (!Uri.TryCreate(playlistUri, target, out var audioUri))
            throw new InvalidDataException("The audio playlist does not contain a supported recording.");
        audioUri = PreferHttps(audioUri);
        if (!IsSupportedSource(audioUri) || audioUri.AbsolutePath.EndsWith(".ram", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The audio playlist does not contain a supported recording.");

        return audioUri;
    }

    private async Task DownloadAsync(Uri uri, string destination, CancellationToken cancellationToken)
    {
        using var response = await GetResponseAsync(uri, cancellationToken);
        if (response.Content.Headers.ContentLength is > MaxAudioBytes)
            throw new InvalidDataException("The legacy recording is too large to convert.");

        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
        {
            total += read;
            if (total > MaxAudioBytes)
                throw new InvalidDataException("The legacy recording is too large to convert.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }

    private async Task<HttpResponseMessage> GetResponseAsync(Uri source, CancellationToken cancellationToken)
    {
        var uri = source;
        var client = httpClientFactory.CreateClient("church-audio");
        for (var redirects = 0; redirects <= 3; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!IsRedirect(response.StatusCode))
            {
                if (!response.IsSuccessStatusCode)
                {
                    var statusCode = response.StatusCode;
                    response.Dispose();
                    throw new HttpRequestException("The legacy audio source returned an unsuccessful response.", null, statusCode);
                }
                return response;
            }

            var location = response.Headers.Location;
            response.Dispose();
            if (location is null || redirects == 3 || !Uri.TryCreate(uri, location, out var next))
                throw new HttpRequestException("The legacy audio source returned an unsupported redirect.");
            uri = PreferHttps(next);
            if (!IsSupportedSource(uri))
                throw new HttpRequestException("The legacy audio source returned an unsupported redirect.");
        }

        throw new HttpRequestException("The legacy audio source redirected too many times.");
    }

    private async Task RunFfmpegAsync(string inputPath, string outputPath, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "ffmpeg",
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-i", inputPath, "-vn", "-threads", "1", "-codec:a", "libmp3lame", "-b:a", "96k", "-f", "mp3", outputPath })
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the audio converter.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ConversionTimeout);
        var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("The legacy audio conversion took too long.");
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }

        var error = await errorTask;
        if (process.ExitCode != 0)
        {
            logger.LogWarning("Legacy audio conversion failed: {ConverterError}", error[..Math.Min(error.Length, 1000)]);
            throw new InvalidDataException("The legacy recording could not be converted.");
        }
    }

    private static Uri PreferHttps(Uri uri) => uri.Scheme == Uri.UriSchemeHttp
        ? new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri
        : uri;

    private static bool IsSupportedSource(Uri uri)
    {
        if (uri.Scheme is not ("http" or "https") || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return false;

        var host = uri.IdnHost;
        var path = uri.AbsolutePath;
        var extension = Path.GetExtension(path);
        if (host.Equals("stgeorgestjoseph.ca", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.stgeorgestjoseph.ca", StringComparison.OrdinalIgnoreCase))
            return path.StartsWith("/Audio/StGeorgeLiturgy/", StringComparison.OrdinalIgnoreCase)
                && extension.Equals(".ra", StringComparison.OrdinalIgnoreCase);

        if (host.Equals("st-takla.org", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.st-takla.org", StringComparison.OrdinalIgnoreCase))
            return path.StartsWith("/Multimedia/00-M3u/003-Masses/", StringComparison.OrdinalIgnoreCase)
                && extension.Equals(".ram", StringComparison.OrdinalIgnoreCase);

        if (host.Equals("islam-christianity.net", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.islam-christianity.net", StringComparison.OrdinalIgnoreCase))
            return path.StartsWith("/liturgies/", StringComparison.OrdinalIgnoreCase)
                && (extension.Equals(".ram", StringComparison.OrdinalIgnoreCase) || extension.Equals(".rm", StringComparison.OrdinalIgnoreCase));

        return false;
    }

    private static bool IsRedirect(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;
}

public sealed class TemporaryAudioFileResult(string filePath) : IResult
{
    public async Task ExecuteAsync(HttpContext httpContext)
    {
        try
        {
            await Results.File(filePath, "audio/mpeg", enableRangeProcessing: true).ExecuteAsync(httpContext);
        }
        finally
        {
            File.Delete(filePath);
        }
    }
}
