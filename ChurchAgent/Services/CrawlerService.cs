using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Microsoft.Extensions.Options;

namespace ChurchAgent;

/// <summary>بيجمع صفحات المواقع (بيحترم robots.txt) ويحوّلها لمقاطع نصية في المكتبة.</summary>
public class CrawlerService
{
    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p","div","br","li","tr","td","th","h1","h2","h3","h4","h5","h6","blockquote","section","article","table","ul","ol","pre"
    };

    private static readonly HashSet<string> SkipExt = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",".jpeg",".png",".gif",".webp",".svg",".pdf",".zip",".rar",".mp3",".mp4",".avi",".doc",".docx",
        ".xls",".xlsx",".ppt",".pptx",".exe",".apk",".css",".js",".ico",".swf",".wav"
    };

    private readonly IHttpClientFactory _factory;
    private readonly KnowledgeStore _store;
    private readonly KnowledgeOptions _opt;
    private readonly ILogger<CrawlerService> _log;
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;

    public CrawlStatus Status { get; } = new();

    public CrawlerService(IHttpClientFactory factory, KnowledgeStore store,
        IOptions<KnowledgeOptions> opt, ILogger<CrawlerService> log)
    {
        _factory = factory;
        _store = store;
        _opt = opt.Value;
        _log = log;
    }

    public bool StartConfiguredSites() =>
        Start(_opt.Sites
            .Where(s => s.StartUrls.Count > 0)
            .Select(s => (s.Name, s.StartUrls, s.MaxPages ?? _opt.MaxPagesPerSite))
            .ToList());

    public bool StartUrl(string url, string? name, int? maxPages) =>
        Start(new List<(string Name, List<string> Urls, int Max)>
        {
            (string.IsNullOrWhiteSpace(name) ? new Uri(url).Host : name!, new List<string> { url },
             Math.Clamp(maxPages ?? _opt.MaxPagesPerSite, 1, 5000))
        });

    public void Stop() => _cts?.Cancel();

    private bool Start(List<(string Name, List<string> Urls, int Max)> jobs)
    {
        lock (_gate)
        {
            if (Status.Running) return false;
            Status.Running = true;
            Status.Error = null;
            Status.Pages = 0;
            Status.Queued = 0;
            Status.Current = "";
        }
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => RunAsync(jobs, token));
        return true;
    }

    private async Task RunAsync(List<(string Name, List<string> Urls, int Max)> jobs, CancellationToken ct)
    {
        try
        {
            foreach (var job in jobs)
            {
                if (ct.IsCancellationRequested) break;
                Status.Site = job.Name;
                await CrawlSiteAsync(job.Name, job.Urls, job.Max, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _log.LogError(ex, "Crawl failed");
            Status.Error = ex.Message;
        }
        finally
        {
            _store.Save();
            Status.Running = false;
            Status.Current = "";
        }
    }

    private async Task CrawlSiteAsync(string site, List<string> startUrls, int max, CancellationToken ct)
    {
        var http = _factory.CreateClient("crawler");
        var hosts = startUrls.Select(u => NormHost(new Uri(u).Host)).ToHashSet();
        var robots = new Dictionary<string, List<string>>();
        var queue = new Queue<string>();
        var seen = new HashSet<string>();

        foreach (var u in startUrls)
            if (seen.Add(Canon(new Uri(u)))) queue.Enqueue(u);

        int pages = 0;
        while (queue.Count > 0 && pages < max && !ct.IsCancellationRequested)
        {
            var url = queue.Dequeue();
            Status.Current = url;
            Status.Queued = queue.Count;

            try
            {
                var uri = new Uri(url);
                if (!await AllowedByRobotsAsync(http, uri, robots, ct)) continue;

                using var resp = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode) continue;

                var mediaType = resp.Content.Headers.ContentType?.MediaType ?? "";
                if (!mediaType.Contains("html", StringComparison.OrdinalIgnoreCase)) continue;

                var finalUri = resp.RequestMessage?.RequestUri ?? uri;
                if (!hosts.Contains(NormHost(finalUri.Host))) continue;

                var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
                if (bytes.Length > 3_000_000) continue;
                var html = Decode(bytes, resp.Content.Headers.ContentType?.CharSet);

                var (title, lines, links) = Parse(html, finalUri);

                var chunks = MakeChunks(lines, _opt.ChunkChars);
                if (chunks.Count > 0)
                {
                    _store.ReplacePage(site, finalUri.ToString(), string.IsNullOrWhiteSpace(title) ? finalUri.Host : title, chunks);
                    pages++;
                    Status.Pages = pages;
                    if (pages % 40 == 0) _store.Save();
                }

                if (seen.Count < 200_000)
                {
                    foreach (var l in links)
                    {
                        if (!hosts.Contains(NormHost(l.Host))) continue;
                        if (SkipExt.Contains(Path.GetExtension(l.AbsolutePath))) continue;
                        if (seen.Add(Canon(l))) queue.Enqueue(l.ToString());
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "Skip {Url}", url);
            }

            await Task.Delay(_opt.DelayMs, ct);
        }

        _store.Save();
    }

    // ---------- أدوات مساعدة ----------

    private static string NormHost(string h) =>
        h.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? h[4..].ToLowerInvariant() : h.ToLowerInvariant();

    private static string Canon(Uri u) =>
        NormHost(u.Host) + u.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped);

    private static (string Title, List<string> Lines, List<Uri> Links) Parse(string html, Uri baseUri)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        var root = doc.DocumentNode;

        var links = new List<Uri>();
        foreach (var a in root.SelectNodes("//a[@href]") ?? Enumerable.Empty<HtmlNode>())
        {
            var href = a.GetAttributeValue("href", "");
            if (string.IsNullOrWhiteSpace(href) || href.StartsWith("#") ||
                href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
                href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) continue;
            if (Uri.TryCreate(baseUri, HtmlEntity.DeEntitize(href), out var abs) &&
                (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps))
                links.Add(new UriBuilder(abs) { Fragment = "" }.Uri);
        }

        var title = HtmlEntity.DeEntitize(root.SelectSingleNode("//title")?.InnerText ?? "").Trim();
        if (title.Length == 0)
            title = HtmlEntity.DeEntitize(root.SelectSingleNode("//h1")?.InnerText ?? "").Trim();
        title = Regex.Replace(title, @"\s+", " ");

        var junk = root.SelectNodes("//script|//style|//noscript|//nav|//footer|//header|//form|//iframe|//svg|//select|//comment()")
                   ?.ToList() ?? new List<HtmlNode>();
        foreach (var n in junk) n.Remove();

        var body = root.SelectSingleNode("//body") ?? root;
        var blocks = body.Descendants()
            .Where(n => n.NodeType == HtmlNodeType.Element && BlockTags.Contains(n.Name))
            .ToList();
        foreach (var n in blocks)
        {
            n.ParentNode.InsertBefore(doc.CreateTextNode("\n"), n);
            n.ParentNode.InsertAfter(doc.CreateTextNode("\n"), n);
        }

        var text = HtmlEntity.DeEntitize(body.InnerText);
        var lines = new List<string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = Regex.Replace(raw, @"\s+", " ").Trim();
            if (line.Length < 3) continue;
            // سطور القوائم/المنيو المتكررة
            if (line.Count(c => c == '|') >= 3 && line.Length < 250) continue;
            lines.Add(line);
        }

        return (title, lines, links);
    }

    private static List<string> MakeChunks(List<string> lines, int size)
    {
        size = Math.Max(400, size);
        var res = new List<string>();
        var sb = new StringBuilder();

        void Flush()
        {
            var s = sb.ToString().Trim();
            if (s.Length > 0) res.Add(s);
            sb.Clear();
        }

        foreach (var l in lines)
        {
            var line = l;
            while (line.Length > size)
            {
                var cut = line.LastIndexOf(' ', size);
                if (cut < size / 2) cut = size;
                Flush();
                res.Add(line[..cut].Trim());
                line = line[cut..].TrimStart();
            }
            if (sb.Length + line.Length > size && sb.Length > 0) Flush();
            sb.AppendLine(line);
        }
        Flush();

        return res.Where(c => c.Length >= 120).ToList();
    }

    private static string Decode(byte[] bytes, string? headerCharset)
    {
        var cs = headerCharset?.Trim('"', '\'', ' ');
        if (string.IsNullOrEmpty(cs))
        {
            var head = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 4096));
            var m = Regex.Match(head, @"charset\s*=\s*[""']?([\w\-]+)", RegexOptions.IgnoreCase);
            if (m.Success) cs = m.Groups[1].Value;
        }
        try { return Encoding.GetEncoding(cs ?? "utf-8").GetString(bytes); }
        catch { return Encoding.UTF8.GetString(bytes); }
    }

    private static async Task<bool> AllowedByRobotsAsync(HttpClient http, Uri uri,
        Dictionary<string, List<string>> cache, CancellationToken ct)
    {
        var host = uri.Authority;
        if (!cache.TryGetValue(host, out var rules))
        {
            rules = new List<string>();
            try
            {
                var txt = await http.GetStringAsync($"{uri.Scheme}://{uri.Authority}/robots.txt", ct);
                bool applies = false;
                foreach (var raw in txt.Split('\n'))
                {
                    var line = raw.Split('#')[0].Trim();
                    if (line.StartsWith("user-agent:", StringComparison.OrdinalIgnoreCase))
                        applies = line[11..].Trim() == "*";
                    else if (applies && line.StartsWith("disallow:", StringComparison.OrdinalIgnoreCase))
                    {
                        var p = line[9..].Trim();
                        if (p.Length > 0) rules.Add(p);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* مفيش robots.txt */ }
            cache[host] = rules;
        }
        var path = uri.PathAndQuery;
        return !rules.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase));
    }
}
