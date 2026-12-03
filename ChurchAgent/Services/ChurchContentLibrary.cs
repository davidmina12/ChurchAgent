using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Microsoft.Extensions.Caching.Memory;

namespace ChurchAgent;

public sealed class ChurchContentLibrary(HttpClient http, IMemoryCache cache)
{
    private static readonly Uri SiteRoot = new("https://st-takla.org/");
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(15);
    private static readonly Dictionary<string, ChurchContentSource> Sources = new(StringComparer.OrdinalIgnoreCase)
    {
        ["masses"] = new("القداسات", "/Multimedia/003-Masses-index.html", ["/Multimedia/03-Masses-n-Liturgies/"]),
        ["theology"] = new("أسئلة العقيدة", "/FAQ-Questions-VS-Answers/St-Takla.org_FAQ_03-Questions-Related-to-Theology-and-Dogma__Al-Lahoot-Wal-3akeeda-index_.html", ["/FAQ-Questions-VS-Answers/03-Questions-Related-to-Theology-and-Dogma__Al-Lahoot-Wal-3akeeda/", "/FAQ-Questions-VS-Answers/St-Takla.org_FAQ_03-Questions-Related-to-Theology-and-Dogma__Al-Lahoot-Wal-3akeeda-index-"]),
        ["bible-questions"] = new("أسئلة الكتاب المقدس", "/FAQ-Questions-VS-Answers/St-Takla.org_FAQ_01-Questions-Related-to-The-Holy-Bible__Al-Ketab-Al-Mokaddas-index_.html", ["/FAQ-Questions-VS-Answers/01-Questions-Related-to-The-Holy-Bible__Al-Ketab-Al-Mokaddas/", "/FAQ-Questions-VS-Answers/St-Takla.org_FAQ_01-Questions-Related-to-The-Holy-Bible__Al-Ketab-Al-Mokaddas-index-"]),
        ["rites"] = new("الطقس الكنسي", "/Coptic-Faith-Creed-Dogma/Coptic-Rite-n-Ritual-Taks-Al-Kanisa/Orthodox-Rites-n-Rituals-000-index.html", ["/Coptic-Faith-Creed-Dogma/Coptic-Rite-n-Ritual-Taks-Al-Kanisa/"])
    };

    public async Task<ChurchContentPage> GetPageAsync(string service, string? requestedPath, CancellationToken cancellationToken)
    {
        if (!Sources.TryGetValue(service, out var source))
            throw new ArgumentException("Unknown church content service.", nameof(service));

        var path = NormalizePath(service, requestedPath);
        var uri = new Uri(SiteRoot, path);
        var html = await GetHtmlAsync(uri, cancellationToken);
        var document = new HtmlDocument();
        document.LoadHtml(html);

        var title = Text(document.DocumentNode.SelectSingleNode("//h1"))
            ?? Text(document.DocumentNode.SelectSingleNode("//title"))
            ?? source.Title;
        var items = GetItems(document, service, uri, path);
        var media = GetMedia(document, uri);
        var contentRoot = FindContentRoot(document);
        var content = contentRoot is null ? "" : SanitizeContent(contentRoot, service, uri);
        var isIndex = requestedPath is null || IsIndexPath(path);

        return new ChurchContentPage(service, source.Title, title, path, uri.ToString(), isIndex, items, media, content);
    }

    private async Task<string> GetHtmlAsync(Uri uri, CancellationToken cancellationToken)
    {
        var key = "church-content:" + uri.AbsoluteUri;
        if (cache.TryGetValue<string>(key, out var cached) && cached is not null)
            return cached;

        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > 8_000_000)
            throw new HttpRequestException("The church content source page is too large to process.");

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length > 8_000_000)
            throw new HttpRequestException("The church content source page is too large to process.");

        var charset = response.Content.Headers.ContentType?.CharSet?.Trim('"', '\'');
        var encoding = string.Equals(charset, "utf-8", StringComparison.OrdinalIgnoreCase)
            ? Encoding.UTF8
            : Encoding.GetEncoding(1256);
        var html = encoding.GetString(bytes);
        cache.Set(key, html, CacheDuration);
        return html;
    }

    private static string NormalizePath(string service, string? requestedPath)
    {
        var source = Sources[service];
        if (string.IsNullOrWhiteSpace(requestedPath))
            return source.RootPath;

        if (!requestedPath.StartsWith('/') || requestedPath.StartsWith("//", StringComparison.Ordinal)
            || requestedPath.Contains('\\') || requestedPath.Contains("..", StringComparison.Ordinal)
            || requestedPath.Contains('#'))
            throw new ArgumentException("Invalid church content path.", nameof(requestedPath));

        if (!Uri.TryCreate(SiteRoot, requestedPath, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.Host.Equals(SiteRoot.Host, StringComparison.OrdinalIgnoreCase)
            || uri.Query.Length != 0)
            throw new ArgumentException("Invalid church content path.", nameof(requestedPath));

        var path = Uri.UnescapeDataString(uri.AbsolutePath);
        if (!path.Equals(source.RootPath, StringComparison.OrdinalIgnoreCase)
            && !source.AllowedPrefixes.Any(prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("The requested path is outside this church content section.", nameof(requestedPath));

        if (!path.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only HTML content pages are supported.", nameof(requestedPath));

        return uri.AbsolutePath;
    }

    private static List<ChurchContentItem> GetItems(HtmlDocument document, string service, Uri currentUri, string currentPath)
    {
        var items = new List<ChurchContentItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var anchors = document.DocumentNode.SelectNodes("//a[@href]");
        if (anchors is null)
            return items;

        foreach (var anchor in anchors)
        {
            var href = WebUtility.HtmlDecode(anchor.GetAttributeValue("href", "")).Trim();
            if (!TryResolveContentPath(service, currentUri, href, out var path)
                || path.Equals(currentPath, StringComparison.OrdinalIgnoreCase)
                || !seen.Add(path))
                continue;

            var title = Text(anchor);
            if (string.IsNullOrWhiteSpace(title))
                continue;

            var isRiteSection = service.Equals("rites", StringComparison.OrdinalIgnoreCase)
                && path.Contains("index____", StringComparison.OrdinalIgnoreCase);
            var type = IsIndexPath(path) || isRiteSection ? "category" : "article";
            items.Add(new ChurchContentItem(title, path, type, "", ""));
        }

        return items;
    }

    private static List<ChurchContentItem> GetMedia(HtmlDocument document, Uri currentUri)
    {
        var items = new List<ChurchContentItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var anchors = document.DocumentNode.SelectNodes("//a[@href]");
        if (anchors is null)
            return items;

        foreach (var anchor in anchors)
        {
            var href = WebUtility.HtmlDecode(anchor.GetAttributeValue("href", "")).Trim();
            if (!Uri.TryCreate(currentUri, href, out var uri)
                || uri.Scheme is not ("http" or "https")
                || !IsMediaPath(uri.AbsolutePath)
                || !seen.Add(uri.ToString()))
                continue;

            var title = Text(anchor);
            if (string.IsNullOrWhiteSpace(title))
                title = Path.GetFileName(uri.AbsolutePath);
            var metadata = Text(anchor.SelectSingleNode("ancestor::tr[1]")) ?? "";
            items.Add(new ChurchContentItem(title, "", "media", uri.ToString(), metadata));
        }

        return items;
    }

    private static bool TryResolveContentPath(string service, Uri currentUri, string href, out string path)
    {
        path = "";
        if (string.IsNullOrWhiteSpace(href) || href.StartsWith('#') || href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(currentUri, href, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.Host.Equals(SiteRoot.Host, StringComparison.OrdinalIgnoreCase)
            || uri.Query.Length != 0)
            return false;

        try
        {
            path = NormalizePath(service, uri.AbsolutePath);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static HtmlNode? FindContentRoot(HtmlDocument document)
    {
        var heading = document.DocumentNode.SelectSingleNode("//h1") ?? document.DocumentNode.SelectSingleNode("//h2");
        if (heading is null)
            return null;

        HtmlNode? best = null;
        for (var node = heading.ParentNode; node is not null && node.Name != "body"; node = node.ParentNode)
        {
            var length = node.InnerText.Length;
            if (length >= 600)
            {
                best = node;
                if (length >= 30000)
                    break;
            }
        }

        return best;
    }

    private static string SanitizeContent(HtmlNode root, string service, Uri currentUri)
    {
        var output = new StringBuilder();
        foreach (var child in root.ChildNodes)
            AppendSafeNode(output, child, service, currentUri);
        return output.ToString();
    }

    private static void AppendSafeNode(StringBuilder output, HtmlNode node, string service, Uri currentUri)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            var text = HtmlEntity.DeEntitize(node.InnerText);
            if (text.Length > 0)
                output.Append(WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(text) ? " " : text));
            return;
        }

        if (node.NodeType != HtmlNodeType.Element || node.Name is "script" or "style" or "iframe" or "object" or "embed" or "form" or "svg" or "nav")
            return;

        if (node.Name == "img")
        {
            var source = WebUtility.HtmlDecode(node.GetAttributeValue("src", "")).Trim();
            if (Uri.TryCreate(currentUri, source, out var imageUri)
                && imageUri.Scheme == Uri.UriSchemeHttps
                && imageUri.Host.Equals(SiteRoot.Host, StringComparison.OrdinalIgnoreCase))
            {
                output.Append("<img loading=\"lazy\" src=\"").Append(WebUtility.HtmlEncode(imageUri.ToString()))
                    .Append("\" alt=\"").Append(WebUtility.HtmlEncode(node.GetAttributeValue("alt", ""))).Append("\">");
            }
            return;
        }

        if (node.Name == "a")
        {
            var href = WebUtility.HtmlDecode(node.GetAttributeValue("href", "")).Trim();
            if (TryResolveContentPath(service, currentUri, href, out var path))
                output.Append("<a href=\"#\" data-church-path=\"").Append(WebUtility.HtmlEncode(path)).Append("\">");
            else
                output.Append("<span>");
            foreach (var child in node.ChildNodes)
                AppendSafeNode(output, child, service, currentUri);
            output.Append(TryResolveContentPath(service, currentUri, href, out _) ? "</a>" : "</span>");
            return;
        }

        if (!AllowedTags.Contains(node.Name))
        {
            foreach (var child in node.ChildNodes)
                AppendSafeNode(output, child, service, currentUri);
            return;
        }

        output.Append('<').Append(node.Name).Append('>');
        foreach (var child in node.ChildNodes)
            AppendSafeNode(output, child, service, currentUri);
        if (node.Name is not ("br" or "hr" or "img"))
            output.Append("</").Append(node.Name).Append('>');
    }

    private static bool IsMediaPath(string path) =>
        Regex.IsMatch(path, @"\.(mp3|mp4|m4a|ogg|oga|wav|wma|ra|ram|mid|midi)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static bool IsIndexPath(string path)
    {
        var fileName = path[(path.LastIndexOf('/') + 1)..];
        return Regex.IsMatch(fileName, @"(?:^|[-_])index(?:-\d+)?_?\.html$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string? Text(HtmlNode? node)
    {
        if (node is null)
            return null;
        var text = HtmlEntity.DeEntitize(node.InnerText);
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

    private static readonly HashSet<string> AllowedTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "span", "br", "hr", "h1", "h2", "h3", "h4", "h5", "h6", "b", "strong", "i", "em", "u", "small", "blockquote", "ul", "ol", "li", "table", "thead", "tbody", "tr", "td", "th", "caption", "sup", "sub"
    };
}

public sealed record ChurchContentSource(string Title, string RootPath, string[] AllowedPrefixes);
public sealed record ChurchContentPage(string Service, string ServiceTitle, string Title, string Path, string Source, bool IsIndex, List<ChurchContentItem> Items, List<ChurchContentItem> Media, string ContentHtml);
public sealed record ChurchContentItem(string Title, string Path, string Type, string Url, string Metadata);
