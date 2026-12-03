using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace ChurchAgent;

public record ReaderBlock(string K, string T);          // K: h | p | li
public record ReaderLink(string Text, string Url);
public record ReaderPage(string Url, string Title, List<ReaderBlock> Blocks, List<ReaderLink> Links, bool Truncated);
public record PraiseItem(string Title, string Url);

/// <summary>
/// قارئ الصفحات: بيجيب صفحة من المواقع المسموحة بس (st-takla.org / stmarkos.org)، يشيل المنيو والإعلانات،
/// ويرجّعها نص نضيف + روابط داخلية عشان الواجهة تعرضها بشكل قراءة مريح داخل التطبيق.
/// </summary>
public class ReaderService
{
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "st-takla.org", "www.st-takla.org", "stmarkos.org", "www.stmarkos.org"
    };

    private static readonly HashSet<string> Blocky = new(StringComparer.OrdinalIgnoreCase)
    {
        "p","div","ul","ol","table","tbody","thead","tfoot","section","article","blockquote","pre","center","dl","dt","dd","main"
    };

    private static readonly string[] SynaxariumSlugs =
    {
        "01-Tout","02-Baba","03-Hatour","04-Keiahk","05-Toba","06-Amshir","07-Bramhat",
        "08-Bermouda","09-Bachans","10-Baounah","11-Abib","12-Mesra","13-Nasiea"
    };

    private static readonly Regex Boiler = new(
        @"^(نرجو الصلاة|Please pray for|Short URL|تقصير الرابط|Copy$|Copied$|tak\.la/|https?://(www\.)?st-takla\.org\S*$|St-Takla\.org\s*(Divider|>|Image)|St-Takla\.org\s*$|صورة في موقع الأنبا تكلا)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private const int MaxBlocks = 1800;
    private static readonly TimeSpan DiskTtl = TimeSpan.FromDays(3);

    private readonly IHttpClientFactory _factory;
    private readonly ILogger<ReaderService> _log;
    private readonly string _cacheDir;
    private readonly ConcurrentDictionary<string, ReaderPage> _mem = new();
    private readonly SemaphoreSlim _praiseGate = new(1, 1);
    private List<PraiseItem>? _praises;
    private DateTime _praisesAt;

    public ReaderService(IHttpClientFactory factory, IHostEnvironment env, IConfiguration cfg, ILogger<ReaderService> log)
    {
        _factory = factory;
        _log = log;
        var dataDir = cfg["DataDirectory"];
        if (string.IsNullOrWhiteSpace(dataDir)) dataDir = Path.Combine(env.ContentRootPath, "App_Data");
        _cacheDir = Path.Combine(dataDir, "cache");
        Directory.CreateDirectory(_cacheDir);
    }

    public static bool IsAllowed(Uri u) =>
        (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) && AllowedHosts.Contains(u.Host);

    // ---------------- قراءة صفحة ----------------

    public async Task<ReaderPage?> GetAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !IsAllowed(uri)) return null;
        var key = uri.AbsoluteUri;

        if (_mem.TryGetValue(key, out var hot)) return hot;

        var file = Path.Combine(_cacheDir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(key))) + ".json");
        try
        {
            if (File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < DiskTtl)
            {
                var cached = JsonSerializer.Deserialize<ReaderPage>(await File.ReadAllTextAsync(file, ct));
                if (cached != null) { _mem[key] = cached; return cached; }
            }
        }
        catch { /* نكمل ونجيب من النت */ }

        var http = _factory.CreateClient("crawler");
        using var resp = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode) return null;

        var finalUri = resp.RequestMessage?.RequestUri ?? uri;
        if (!IsAllowed(finalUri)) return null;

        var mediaType = resp.Content.Headers.ContentType?.MediaType ?? "";
        if (!mediaType.Contains("html", StringComparison.OrdinalIgnoreCase)) return null;

        var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
        if (bytes.Length > 4_000_000) return null;

        var html = Decode(bytes, resp.Content.Headers.ContentType?.CharSet);
        var page = Parse(html, finalUri);

        _mem[key] = page;
        try { await File.WriteAllTextAsync(file, JsonSerializer.Serialize(page), ct); } catch { }
        if (_mem.Count > 300) _mem.Clear();
        return page;
    }

    // ---------------- السنكسار ----------------

    public async Task<string?> ResolveSynaxariumAsync(int month, int day, CancellationToken ct)
    {
        if (month < 1 || month > 13 || day < 1 || day > 30) return null;

        var monthUrl = "https://st-takla.org/Full-Free-Coptic-Books/Synaxarium-or-Synaxarion/El-Seneksar-or-Sanaksar-"
                       + SynaxariumSlugs[month - 1] + ".html";
        var page = await GetAsync(monthUrl, ct);
        if (page == null) return null;

        var rx = new Regex(@"/Synaxarium-or-Synaxarion/(\d\d)-[^/]+/(\d\d)-[^/]+\.html", RegexOptions.IgnoreCase);
        foreach (var l in page.Links)
        {
            var m = rx.Match(Uri.UnescapeDataString(l.Url));
            if (m.Success && int.Parse(m.Groups[1].Value) == month && int.Parse(m.Groups[2].Value) == day)
                return l.Url;
        }
        return monthUrl; // لو اليوم مش لاقيينه نفتح فهرس الشهر
    }

    // ---------------- فهرس المدائح ----------------

    public async Task<(int Total, List<PraiseItem> Items)> SearchPraisesAsync(string? q, CancellationToken ct)
    {
        await _praiseGate.WaitAsync(ct);
        try
        {
            if (_praises == null || DateTime.UtcNow - _praisesAt > TimeSpan.FromDays(2))
            {
                _praises = await LoadPraisesAsync(ct);
                _praisesAt = DateTime.UtcNow;
            }
        }
        finally { _praiseGate.Release(); }

        var all = _praises ?? new();
        var tokens = TextUtil.Normalize(q ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = tokens.Length == 0
            ? all
            : all.Where(p =>
              {
                  var n = TextUtil.Normalize(p.Title);
                  return tokens.All(t => n.Contains(t, StringComparison.Ordinal));
              }).ToList();
        return (all.Count, hits.Take(120).ToList());
    }

    private async Task<List<PraiseItem>> LoadPraisesAsync(CancellationToken ct)
    {
        var file = Path.Combine(_cacheDir, "praises.json");
        try
        {
            if (File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < DiskTtl)
            {
                var cached = JsonSerializer.Deserialize<List<PraiseItem>>(await File.ReadAllTextAsync(file, ct));
                if (cached is { Count: > 0 }) return cached;
            }
        }
        catch { }

        var items = new List<PraiseItem>();
        var seen = new HashSet<string>();
        for (int i = 1; i <= 20; i++)
        {
            var url = $"https://st-takla.org/Lyrics-Spiritual-Songs/Orthodox-Coptic-Lyrics-Praise-Glory-index-{i:00}.html";
            ReaderPage? page = null;
            try { page = await GetAsync(url, ct); } catch (OperationCanceledException) { throw; } catch { }
            if (page == null) { if (i > 1) break; continue; }

            foreach (var l in page.Links)
            {
                if (l.Text.Length < 3) continue;
                if (!l.Url.Contains("/Lyrics-Spiritual-Songs/", StringComparison.OrdinalIgnoreCase)) continue;
                if (l.Url.Contains("index", StringComparison.OrdinalIgnoreCase)) continue;
                if (seen.Add(l.Url)) items.Add(new PraiseItem(l.Text, l.Url));
            }
            await Task.Delay(200, ct);
        }

        if (items.Count > 0)
        {
            try { await File.WriteAllTextAsync(file, JsonSerializer.Serialize(items), ct); } catch { }
        }
        return items;
    }

    // ---------------- التحليل ----------------

    private sealed class Ctx
    {
        public List<ReaderBlock> Blocks = new();
        public StringBuilder Buf = new();
        public string Kind = "p";
        public Uri Base = null!;
        public List<ReaderLink> Links = new();
        public HashSet<string> Seen = new();
    }

    private static ReaderPage Parse(string html, Uri baseUri)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        var root = doc.DocumentNode;

        var title = HtmlEntity.DeEntitize(root.SelectSingleNode("//title")?.InnerText ?? "").Trim();
        if (title.Length == 0) title = HtmlEntity.DeEntitize(root.SelectSingleNode("//h1")?.InnerText ?? "").Trim();
        title = Regex.Replace(title, @"\s*[|<]\s*(موقع الأنبا تكلا|St-Takla\.org).*$", "", RegexOptions.IgnoreCase);
        title = Regex.Replace(title, @"\s+", " ").Trim();

        var junk = root.SelectNodes(
            "//script|//style|//noscript|//nav|//footer|//header|//form|//iframe|//svg|//select|//button|//input|//textarea|//comment()|" +
            "//*[contains(@class,'breadcrumb')]|//*[@id='disqus_thread']|//*[contains(@class,'navbar')]")
            ?.ToList() ?? new List<HtmlNode>();
        foreach (var n in junk) n.Remove();

        var body = root.SelectSingleNode("//body") ?? root;
        var ctx = new Ctx { Base = baseUri };
        Walk(body, ctx);
        Flush(ctx);

        var truncated = ctx.Blocks.Count > MaxBlocks;
        var blocks = truncated ? ctx.Blocks.Take(MaxBlocks).ToList() : ctx.Blocks;

        // إزالة التكرار المتتالي
        var dedup = new List<ReaderBlock>();
        foreach (var b in blocks)
            if (dedup.Count == 0 || dedup[^1].T != b.T) dedup.Add(b);

        if (title.Length == 0) title = dedup.FirstOrDefault(b => b.K == "h")?.T ?? baseUri.Host;
        return new ReaderPage(baseUri.AbsoluteUri, title, dedup, ctx.Links, truncated);
    }

    private static void Walk(HtmlNode n, Ctx c)
    {
        foreach (var ch in n.ChildNodes)
        {
            if (ch.NodeType == HtmlNodeType.Text) c.Buf.Append(HtmlEntity.DeEntitize(ch.InnerText));
            else if (ch.NodeType == HtmlNodeType.Element) Element(ch, c);
        }
    }

    private static void Element(HtmlNode e, Ctx c)
    {
        var name = e.Name.ToLowerInvariant();
        switch (name)
        {
            case "br": c.Buf.Append('\n'); return;
            case "img": case "script": case "style": return;
            case "a": Anchor(e, c); return;
            case "tr": Row(e, c); return;
            case "h1": case "h2": case "h3": case "h4": case "h5": case "h6":
                Flush(c); c.Kind = "h"; Walk(e, c); Flush(c); return;
            case "li":
                Flush(c); c.Kind = "li"; Walk(e, c); Flush(c); return;
            default:
                if (Blocky.Contains(name)) { Flush(c); Walk(e, c); Flush(c); }
                else Walk(e, c);
                return;
        }
    }

    private static void Anchor(HtmlNode a, Ctx c)
    {
        var text = Regex.Replace(HtmlEntity.DeEntitize(a.InnerText), @"\s+", " ").Trim();
        var href = a.GetAttributeValue("href", "");
        if (text.Length == 0) return;

        if (!string.IsNullOrWhiteSpace(href) && !href.StartsWith("#") &&
            !href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) &&
            !href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(c.Base, HtmlEntity.DeEntitize(href), out var abs) &&
            (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps))
        {
            var clean = new UriBuilder(abs) { Fragment = "" }.Uri.AbsoluteUri.Replace(")", "%29");
            var label = text.Replace("[", "(").Replace("]", ")");
            c.Buf.Append('[').Append(label).Append("](").Append(clean).Append(')');
            if (c.Seen.Add(clean)) c.Links.Add(new ReaderLink(text, clean));
        }
        else
        {
            c.Buf.Append(text);
        }
    }

    private static void Row(HtmlNode tr, Ctx c)
    {
        Flush(c);
        var parts = new List<string>();
        foreach (var cell in tr.ChildNodes.Where(x => x.Name == "td" || x.Name == "th"))
        {
            var sub = new Ctx { Base = c.Base, Links = c.Links, Seen = c.Seen };
            Walk(cell, sub);
            Flush(sub);
            var txt = string.Join(" ", sub.Blocks.Select(b => b.T));
            if (txt.Length > 0) parts.Add(txt);
        }
        if (parts.Count > 0) c.Blocks.Add(new ReaderBlock("p", string.Join(" — ", parts)));
    }

    private static void Flush(Ctx c)
    {
        if (c.Buf.Length == 0) { c.Kind = "p"; return; }
        var text = c.Buf.ToString();
        c.Buf.Clear();
        foreach (var raw in text.Split('\n'))
        {
            var line = Regex.Replace(raw, @"[ \t\r\u00A0]+", " ").Trim();
            if (line.Length < 2 || Boiler.IsMatch(line)) continue;
            c.Blocks.Add(new ReaderBlock(c.Kind, line));
        }
        c.Kind = "p";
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
}
