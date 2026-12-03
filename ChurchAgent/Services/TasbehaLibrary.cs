using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Microsoft.Extensions.Caching.Memory;

namespace ChurchAgent;

public sealed class TasbehaLibrary(HttpClient http, IMemoryCache cache)
{
    private static readonly Uri SiteRoot = new("https://tasbeha.org/");
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    public async Task<TasbehaPage> GetPageAsync(string section, string? path, CancellationToken cancellationToken)
    {
        var normalizedSection = section.Trim().ToLowerInvariant();
        if (normalizedSection is not ("text" or "audio"))
            throw new ArgumentException("Unknown hymn library section.", nameof(section));

        var pagePath = NormalizePagePath(normalizedSection, path);
        var uri = new Uri(SiteRoot, pagePath);
        var html = await GetHtmlAsync(uri, cancellationToken);
        var document = new HtmlDocument();
        document.LoadHtml(html);

        var title = Text(document.DocumentNode.SelectSingleNode("//h1")) ?? (normalizedSection == "text" ? "Hymn Library" : "Hymns");
        var subtitle = Text(document.DocumentNode.SelectSingleNode("//*[contains(concat(' ',normalize-space(@class),' '),' lu-group-intro ')]"))
            ?? Text(document.DocumentNode.SelectSingleNode("//*[contains(concat(' ',normalize-space(@class),' '),' mp-artist ')]"))
            ?? "";
        var isHymnPage = IsHymnPage(pagePath);
        var items = isHymnPage ? new List<TasbehaItem>() : GetBrowseItems(document, normalizedSection, pagePath);
        var lines = isHymnPage ? GetHymnLines(document) : new List<TasbehaLine>();
        var recordings = isHymnPage ? GetHymnRecordings(document) : new List<TasbehaItem>();

        var copticTitle = Text(FindByClass(document.DocumentNode, "hp-cop"));
        var arabicTitle = Text(FindByClass(document.DocumentNode, "hp-ar"));
        var breadcrumbs = GetBreadcrumbs(document, normalizedSection);

        return new TasbehaPage(normalizedSection, pagePath, title, subtitle, copticTitle, arabicTitle, breadcrumbs, items, lines, recordings);
    }

    public async Task<string?> GetRecordingUrlAsync(string hymnPath, int recordingId, CancellationToken cancellationToken)
    {
        if (recordingId <= 0 || !IsHymnPage(hymnPath))
            return null;

        var uri = new Uri(SiteRoot, $"{hymnPath}?mid={recordingId}");
        var html = await GetHtmlAsync(uri, cancellationToken);
        var document = new HtmlDocument();
        document.LoadHtml(html);
        var source = document.DocumentNode.SelectSingleNode("//audio[@id='hymn-audio']")?.GetAttributeValue("src", "");
        if (string.IsNullOrWhiteSpace(source) || !Uri.TryCreate(uri, source, out var audioUri) || audioUri.Scheme != Uri.UriSchemeHttps)
            return null;

        var validHost = audioUri.Host.Equals("tasbeha.org", StringComparison.OrdinalIgnoreCase)
            || audioUri.Host.Equals("media.tasbeha.org", StringComparison.OrdinalIgnoreCase);
        var validPath = audioUri.AbsolutePath.StartsWith("/media/mp3/", StringComparison.OrdinalIgnoreCase)
            || audioUri.AbsolutePath.StartsWith("/mp3/", StringComparison.OrdinalIgnoreCase);
        return validHost && validPath ? audioUri.ToString() : null;
    }

    private async Task<string> GetHtmlAsync(Uri uri, CancellationToken cancellationToken)
    {
        var cacheKey = "tasbeha-html:" + uri.AbsoluteUri;
        if (cache.TryGetValue<string>(cacheKey, out var cached) && cached is not null)
            return cached;

        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > 4_000_000)
            throw new HttpRequestException("The hymn source page is too large to process.");

        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        if (html.Length > 4_000_000)
            throw new HttpRequestException("The hymn source page is too large to process.");
        cache.Set(cacheKey, html, CacheDuration);
        return html;
    }

    private static string NormalizePagePath(string section, string? requestedPath)
    {
        if (string.IsNullOrWhiteSpace(requestedPath))
            return section == "text" ? "/hymn_library/" : "/mp3/Hymns.html";

        if (!requestedPath.StartsWith('/') || requestedPath.StartsWith("//", StringComparison.Ordinal)
            || requestedPath.Contains('\\') || requestedPath.Contains("..", StringComparison.Ordinal))
            throw new ArgumentException("Invalid hymn library path.", nameof(requestedPath));

        if (!Uri.TryCreate(SiteRoot, requestedPath, out var uri)
            || !uri.Host.Equals(SiteRoot.Host, StringComparison.OrdinalIgnoreCase)
            || uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Invalid hymn library path.", nameof(requestedPath));

        var path = Uri.UnescapeDataString(uri.AbsolutePath);
        if (section == "audio")
        {
            if (!path.StartsWith("/mp3/Hymns/", StringComparison.OrdinalIgnoreCase)
                && !path.Equals("/mp3/Hymns.html", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Invalid hymn audio category.", nameof(requestedPath));
            if (!path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || uri.Query.Length != 0)
                throw new ArgumentException("Invalid hymn audio category.", nameof(requestedPath));
            return uri.AbsolutePath;
        }

        var validTextPath = path.Equals("/hymn_library/", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/hymn_library/all-categories", StringComparison.OrdinalIgnoreCase)
            || Regex.IsMatch(path, @"^/hymn_library/cat/\d+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)
            || path.Equals("/hymn_library/lessons", StringComparison.OrdinalIgnoreCase)
            || Regex.IsMatch(path, @"^/hymn(?:_library/view)?/\d+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        if (!validTextPath)
            throw new ArgumentException("Invalid hymn text category.", nameof(requestedPath));

        if (path.Equals("/hymn_library/lessons", StringComparison.OrdinalIgnoreCase))
        {
            if (uri.Query.Length > 0 && !Regex.IsMatch(uri.Query, @"^\?g=[12]$", RegexOptions.CultureInvariant))
                throw new ArgumentException("Invalid hymn lesson group.", nameof(requestedPath));
            return uri.AbsolutePath + uri.Query;
        }

        return uri.AbsolutePath;
    }

    private static List<TasbehaItem> GetBrowseItems(HtmlDocument document, string section, string currentPagePath)
    {
        var items = new List<TasbehaItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var content = document.DocumentNode.SelectSingleNode("//main") ?? document.DocumentNode;
        var anchors = content.SelectNodes(".//a[@href]");
        if (anchors is not null)
        {
            foreach (var anchor in anchors)
            {
                var href = HtmlEntity.DeEntitize(anchor.GetAttributeValue("href", "")).Trim();
                if (!TryGetLibraryPath(href, section, out var path) || path.Equals(currentPagePath, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (section == "audio" && (HasClass(anchor, "fp-who") || HasClass(anchor, "fp-play") || HasClass(anchor, "fp-shuffle")))
                    continue;

                var isTextHymn = section == "text" && IsHymnPage(path);
                var isLessonGroup = section == "text" && IsWithinClass(anchor, "lu-groups");
                var isAllCategoriesItem = section == "text" && IsWithinClass(anchor, "lib-tree");
                var isTextCategory = section == "text" && (HasClass(anchor, "cp-card") || IsWithinClass(anchor, "mp-card-h") || isLessonGroup || isAllCategoriesItem || path.Equals("/hymn_library/all-categories", StringComparison.OrdinalIgnoreCase));
                if (section == "text" && !(isTextHymn && (HasClass(anchor, "cp-name") || HasClass(anchor, "lu-link") || IsWithinClass(anchor, "mp-card-h")) || isTextCategory))
                    continue;

                var kind = section == "audio" ? "album" : isTextHymn ? "hymn" : "category";
                if (!seen.Add(kind + ":" + path))
                    continue;

                var titleNode = section == "audio"
                    ? FindByClass(anchor, "fp-sr") ?? FindByClass(anchor, "ts-tcover-t")
                    : FindByClass(anchor, "cp-card-en") ?? FindByClass(anchor, "lib-en") ?? FindByClass(anchor, "lu-hymn");
                var title = HasClass(anchor, "lu-link")
                    ? DirectText(titleNode)
                    : Text(titleNode);
                if (string.IsNullOrWhiteSpace(title) && (section != "audio" || anchor.ParentNode?.Name == "h2" || HasClass(anchor, "cp-name") || HasClass(anchor, "mp-card-h") || isLessonGroup))
                    title = Text(anchor);

                var cardNode = FindAncestorByClass(anchor, "mp-card");
                var rowNode = FindAncestorByClass(anchor, "cp-row");
                var treeItemNode = anchor.SelectSingleNode("ancestor::li[1]");
                var arabicTitle = Text(FindByClass(anchor, "cp-card-ar"))
                    ?? Text(FindByClass(rowNode, "cp-ar"))
                    ?? Text(FindByClass(anchor, "lib-ar"))
                    ?? Text(FindByClass(cardNode, "lp-card-ar"))
                    ?? Text(FindByClass(anchor, "mp-ar"))
                    ?? Text(FindByClass(anchor, "arabictext"))
                    ?? "";
                if (section == "audio" && string.IsNullOrWhiteSpace(arabicTitle) && anchor.ParentNode?.Name == "h2")
                {
                    var sectionNode = anchor.SelectSingleNode("ancestor::*[contains(concat(' ',normalize-space(@class),' '),' fp-sec ')]");
                    arabicTitle = Text(FindByClass(sectionNode, "mp-ar")) ?? "";
                }
                if (string.IsNullOrWhiteSpace(title))
                    continue;

                var metadata = Text(FindByClass(anchor, "fp-t-meta"))
                    ?? Text(FindByClass(anchor, "cp-card-n"))
                    ?? Text(FindByClass(rowNode, "cp-recs"))
                    ?? Text(FindByClass(cardNode, "mp-card-n"))
                    ?? Text(FindByClass(anchor, "lu-grp-count"))
                    ?? Text(FindByClass(treeItemNode, "lib-count"))
                    ?? "";
                items.Add(new TasbehaItem(title, arabicTitle, kind, path, metadata, "", 0));
            }
        }

        var tracks = content.SelectNodes(".//tr[contains(concat(' ',normalize-space(@class),' '),' mediarow ')]");
        if (section == "audio" && tracks is not null)
        {
            foreach (var track in tracks)
            {
                var file = track.GetAttributeValue("data-file", "").Trim();
                if (!TryGetAudioUrl(file, out var audioUrl))
                    continue;

                var title = Text(FindByClass(track, "english")) ?? Text(FindByClass(track, "mediatitle")) ?? "Track";
                var duration = Text(FindByClass(track, "duration")) ?? "";
                items.Add(new TasbehaItem(title, "", "track", "", duration, audioUrl, 0));
            }
        }

        return items;
    }

    private static List<TasbehaLine> GetHymnLines(HtmlDocument document)
    {
        var lines = new List<TasbehaLine>();
        var nodes = document.DocumentNode.SelectNodes("//*[contains(concat(' ',normalize-space(@class),' '),' sync-line ')]");
        if (nodes is null)
            return lines;

        foreach (var node in nodes)
        {
            var coptic = Text(FindByClass(node, "sync-coptic")) ?? "";
            var transliteration = Text(FindByClass(node, "sync-translit")) ?? "";
            var english = Text(FindByClass(node, "sync-english")) ?? "";
            var arabic = Text(FindByClass(node, "sync-arabic")) ?? "";
            if (coptic.Length + transliteration.Length + english.Length + arabic.Length == 0)
                continue;
            lines.Add(new TasbehaLine(coptic, transliteration, english, arabic));
        }

        return lines;
    }

    private static List<TasbehaItem> GetHymnRecordings(HtmlDocument document)
    {
        var recordings = new List<TasbehaItem>();
        var nodes = document.DocumentNode.SelectNodes("//*[contains(concat(' ',normalize-space(@class),' '),' hp-rec ')]");
        if (nodes is null)
            return recordings;

        foreach (var node in nodes)
        {
            var link = FindByClass(node, "hp-rec-play") ?? FindByClass(node, "hp-rec-title");
            var href = link?.GetAttributeValue("href", "") ?? "";
            if (!Uri.TryCreate(SiteRoot, href, out var uri))
                continue;
            var mid = System.Web.HttpUtility.ParseQueryString(uri.Query)["mid"];
            if (!int.TryParse(mid, out var recordingId) || recordingId <= 0)
                continue;

            var title = Text(FindByClass(node, "hp-rec-title")) ?? "Recording";
            var artist = Text(node.ParentNode?.ParentNode?.SelectSingleNode("./h3")) ?? "";
            var duration = Text(FindByClass(node, "hp-rec-len")) ?? "";
            recordings.Add(new TasbehaItem(title, artist, "recording", "", duration, "", recordingId));
        }

        return recordings;
    }

    private static List<TasbehaBreadcrumb> GetBreadcrumbs(HtmlDocument document, string section)
    {
        var breadcrumbs = new List<TasbehaBreadcrumb>
        {
            new(section == "text" ? "Hymn Library" : "Hymns", section == "text" ? "/hymn_library/" : "/mp3/Hymns.html")
        };
        var nodes = document.DocumentNode.SelectNodes("//nav[contains(concat(' ',normalize-space(@class),' '),' hp-crumbs ')]//a[@href]");
        if (nodes is null)
            return breadcrumbs;

        foreach (var anchor in nodes)
        {
            var href = anchor.GetAttributeValue("href", "");
            if (!TryGetLibraryPath(href, section, out var path))
                continue;
            var title = Text(anchor);
            if (!string.IsNullOrWhiteSpace(title) && !breadcrumbs.Any(item => item.Path == path))
                breadcrumbs.Add(new TasbehaBreadcrumb(title, path));
        }

        return breadcrumbs;
    }

    private static bool TryGetLibraryPath(string href, string section, out string path)
    {
        path = "";
        if (!Uri.TryCreate(SiteRoot, href, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.Host.Equals(SiteRoot.Host, StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            path = NormalizePagePath(section, uri.PathAndQuery);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool TryGetAudioUrl(string file, out string url)
    {
        url = "";
        var decoded = Uri.UnescapeDataString(file);
        if (!decoded.StartsWith("Hymns/", StringComparison.OrdinalIgnoreCase)
            || !decoded.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            return false;

        var segments = decoded.Split('/');
        if (segments.Any(segment => segment is "" or "." or ".."))
            return false;

        url = "https://media.tasbeha.org/mp3/" + string.Join('/', segments.Select(Uri.EscapeDataString));
        return true;
    }

    private static bool IsHymnPage(string path) => Regex.IsMatch(path, @"^/hymn(?:_library/view)?/\d+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static HtmlNode? FindByClass(HtmlNode? node, string className) =>
        node?.SelectSingleNode($".//*[contains(concat(' ',normalize-space(@class),' '),' {className} ')]");

    private static HtmlNode? FindAncestorByClass(HtmlNode node, string className)
    {
        for (var current = node; current is not null; current = current.ParentNode)
        {
            if (HasClass(current, className))
                return current;
        }

        return null;
    }

    private static bool IsWithinClass(HtmlNode node, string className) => FindAncestorByClass(node, className) is not null;

    private static string? DirectText(HtmlNode? node)
    {
        if (node is null)
            return null;
        var text = string.Concat(node.ChildNodes.Where(child => child.NodeType == HtmlNodeType.Text).Select(child => child.InnerText));
        return Regex.Replace(HtmlEntity.DeEntitize(text), @"\s+", " ").Trim();
    }

    private static bool HasClass(HtmlNode node, string className) =>
        node.GetAttributeValue("class", "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(className, StringComparer.Ordinal);

    private static string? Text(HtmlNode? node)
    {
        if (node is null)
            return null;
        var text = HtmlEntity.DeEntitize(node.InnerText);
        return Regex.Replace(text, @"\s+", " ").Trim();
    }
}

public sealed record TasbehaPage(
    string Section,
    string Path,
    string Title,
    string Subtitle,
    string? CopticTitle,
    string? ArabicTitle,
    List<TasbehaBreadcrumb> Breadcrumbs,
    List<TasbehaItem> Items,
    List<TasbehaLine> Lines,
    List<TasbehaItem> Recordings);

public sealed record TasbehaBreadcrumb(string Title, string Path);
public sealed record TasbehaItem(string Title, string ArabicTitle, string Type, string Path, string Duration, string AudioUrl, int RecordingId);
public sealed record TasbehaLine(string Coptic, string Transliteration, string English, string Arabic);
