using System.Net;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using HtmlAgilityPack;
using Microsoft.Extensions.Caching.Memory;

namespace ChurchAgent;

public sealed class BibleCommentaryService(IHttpClientFactory clients, IMemoryCache cache)
{
    private const string IndexUrl = "https://www.stmarkos.org/index.php/ar/2013-12-28-16-52-18/2013-12-28-17-02-27";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(6);
    private static readonly Uri SourceRoot = new("https://www.stmarkos.org/");

    public async Task<IReadOnlyList<BibleCommentaryItem>> GetBooksAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue<IReadOnlyList<BibleCommentaryItem>>("bible-commentary-books", out var cached) && cached is not null)
            return cached;

        using var response = await clients.CreateClient("crawler").GetAsync(IndexUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > 5_000_000)
            throw new HttpRequestException("The commentary index is too large to process.");

        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        if (html.Length > 5_000_000)
            throw new HttpRequestException("The commentary index is too large to process.");

        var document = new HtmlDocument();
        document.LoadHtml(html);
        var result = new List<BibleCommentaryItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var anchors = document.DocumentNode.SelectNodes("//a[@href]");
        if (anchors is not null)
        {
            foreach (var anchor in anchors)
            {
                var href = WebUtility.HtmlDecode(anchor.GetAttributeValue("href", "")).Trim();
                if (!Uri.TryCreate(SourceRoot, href, out var uri)
                    || uri.Scheme != Uri.UriSchemeHttps
                    || !uri.IdnHost.Equals(SourceRoot.IdnHost, StringComparison.OrdinalIgnoreCase)
                    || !uri.AbsolutePath.StartsWith("/explainbible/", StringComparison.OrdinalIgnoreCase)
                    || !uri.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                    || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                    continue;

                var title = Regex.Replace(HtmlEntity.DeEntitize(anchor.InnerText), @"\s+", " ").Trim();
                if (title.Length < 2 || !seen.Add(uri.AbsolutePath))
                    continue;

                var id = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(uri.AbsolutePath)))[..20].ToLowerInvariant();
                result.Add(new BibleCommentaryItem(id, title));
                cache.Set("bible-commentary-pdf:" + id, uri, CacheDuration);
            }
        }

        if (result.Count == 0)
            throw new HttpRequestException("No Bible commentary PDFs were found on the configured source page.");

        cache.Set("bible-commentary-books", result, CacheDuration);
        return result;
    }

    public async Task<byte[]?> GetPdfAsync(string id, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length != 20
            || !cache.TryGetValue<Uri>("bible-commentary-pdf:" + id, out var uri) || uri is null)
        {
            await GetBooksAsync(cancellationToken);
            if (!cache.TryGetValue<Uri>("bible-commentary-pdf:" + id, out uri) || uri is null)
                return null;
        }

        using var response = await clients.CreateClient("crawler").GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > 50_000_000)
            throw new HttpRequestException("The commentary PDF is too large to display.");

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length > 50_000_000 || bytes.Length < 5 || !bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
            throw new HttpRequestException("The commentary source did not return a valid PDF.");
        return bytes;
    }
}

public sealed record BibleCommentaryItem(string Id, string Title);
