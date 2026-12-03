using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using ChurchAgent;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

// لازم عشان صفحات قديمة بترميز windows-1256
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AnthropicOptions>(builder.Configuration.GetSection("Anthropic"));
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection("Gemini"));
builder.Services.Configure<KnowledgeOptions>(builder.Configuration.GetSection("Knowledge"));

builder.Services.AddSingleton<KnowledgeStore>();
builder.Services.AddSingleton<CrawlerService>();
builder.Services.AddSingleton<ReaderService>();
builder.Services.AddSingleton<BibleService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<LegacyAudioPlaybackService>();
builder.Services.AddSingleton<BibleCommentaryService>();
builder.Services.AddHttpClient<TasbehaLibrary>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(25);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("AlRaai/1.0 (hymn library)");
    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar,en;q=0.8");
});
builder.Services.AddHttpClient<ChurchContentLibrary>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("AlRaai/1.0 (church content library)");
    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar,en;q=0.8");
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AutomaticDecompression = DecompressionMethods.All
});
builder.Services.AddHttpClient("church-audio", client =>
{
    client.Timeout = TimeSpan.FromMinutes(3);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("AlRaai/1.0 (church audio playback)");
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

// المزوّد: Gemini (مجاني) أو Claude (مدفوع) من إعداد Provider
var provider = builder.Configuration["Provider"] ?? "Gemini";
if (provider.Equals("Claude", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddHttpClient<IChatService, ClaudeService>(c =>
    {
        c.BaseAddress = new Uri("https://api.anthropic.com/");
        c.Timeout = TimeSpan.FromMinutes(5);
    });
else
    builder.Services.AddHttpClient<IChatService, GeminiService>(c =>
    {
        c.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
        c.Timeout = TimeSpan.FromMinutes(5);
    });

builder.Services.AddHttpClient("bible", c =>
{
    c.Timeout = TimeSpan.FromSeconds(90);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("AlRaai/1.0 (church companion app)");
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AutomaticDecompression = DecompressionMethods.All
});

builder.Services.AddHttpClient("crawler", c =>
{
    c.Timeout = TimeSpan.FromSeconds(25);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("ChurchAgentBot/1.0 (personal educational project)");
    c.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar,en;q=0.8");
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AutomaticDecompression = DecompressionMethods.All
});

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("chat", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    o.AddPolicy("api", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 90,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    o.AddPolicy("hymns", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    o.AddPolicy("church-audio", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});

var app = builder.Build();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers.ContentSecurityPolicy =
        "default-src 'self'; img-src 'self' data: https:; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com data:; script-src 'self'; connect-src 'self'; media-src 'self' https:; frame-src 'self'; base-uri 'self'; form-action 'self'";
    await next();
});

app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();

var kopt = app.Services.GetRequiredService<IOptions<KnowledgeOptions>>().Value;
var store = app.Services.GetRequiredService<KnowledgeStore>();
var crawler = app.Services.GetRequiredService<CrawlerService>();

bool IsAdmin(HttpContext c) =>
    !string.IsNullOrWhiteSpace(kopt.AdminKey) && c.Request.Headers["X-Admin-Key"] == kopt.AdminKey;

// ---------- الشات (Server-Sent Events) ----------
app.MapPost("/api/chat", async (HttpContext ctx, ChatRequest req, IChatService claude) =>
{
    var msgs = (req.Messages ?? new())
        .Where(m => (m.Role == "user" || m.Role == "assistant") && !string.IsNullOrWhiteSpace(m.Content))
        .Select(m => new ChatMessage(m.Role, m.Content.Length > 8000 ? m.Content[..8000] : m.Content))
        .TakeLast(20)
        .ToList();
    while (msgs.Count > 0 && msgs[0].Role != "user") msgs.RemoveAt(0);
    if (msgs.Count == 0 || msgs[^1].Role != "user")
    {
        ctx.Response.StatusCode = 400;
        return;
    }

    ctx.Response.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers["X-Accel-Buffering"] = "no";
    ctx.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

    async Task Emit(object o)
    {
        var json = JsonSerializer.Serialize(o);
        await ctx.Response.WriteAsync($"data: {json}\n\n", ctx.RequestAborted);
        await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
    }

    try
    {
        if (!claude.HasKey)
        {
            await Emit(new { type = "error", code = "nokey", message = "API key is missing." });
        }
        else
        {
            await claude.RunAsync(msgs, req.Lang ?? "ar", Emit, ctx.RequestAborted);
        }
        await Emit(new { type = "done" });
    }
    catch (OperationCanceledException) { }
    catch (Exception)
    {
        try { await Emit(new { type = "error", code = "generic", message = "An unexpected server error occurred." }); } catch { }
    }
}).RequireRateLimiting("chat");

// ---------- الكتاب المقدس ----------
app.MapGet("/api/bible/books", async (BibleService bible, CancellationToken ct) =>
{
    var ready = await bible.EnsureAsync(ct);
    if (!ready) return Results.Json(new { ready = false, error = bible.Error });

    var books = BibleService.Books.Select((b, i) => new
    {
        n = i + 1,
        ar = b.Ar,
        en = b.En,
        ot = i < 39,
        chapters = bible.ChapterCount(i + 1)
    });
    return Results.Json(new { ready = true, books });
}).RequireRateLimiting("api");

app.MapGet("/api/bible/chapter", async (int b, int c, BibleService bible, CancellationToken ct) =>
{
    if (!await bible.EnsureAsync(ct)) return Results.Json(new { ready = false, error = bible.Error });
    var verses = bible.Chapter(b, c);
    if (verses == null) return Results.NotFound();
    var book = BibleService.Books[b - 1];
    return Results.Json(new { ready = true, b, c, ar = book.Ar, en = book.En, chapters = bible.ChapterCount(b), verses });
}).RequireRateLimiting("api");

app.MapGet("/api/bible/search", async (string q, BibleService bible, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(q) || q.Length > 100) return Results.BadRequest();
    if (!await bible.EnsureAsync(ct)) return Results.Json(new { ready = false, error = bible.Error });
    var (total, hits) = bible.Search(q);
    return Results.Json(new
    {
        ready = true,
        total,
        hits = hits.Select(h => new { b = h.B, c = h.C, v = h.V, ar = BibleService.Books[h.B - 1].Ar, text = h.Text })
    });
}).RequireRateLimiting("api");

// ---------- مكتبة الألحان والمحتوى الكنسي داخل الراعي ----------
app.MapGet("/api/hymns", async (string? section, string? path, HttpContext context, TasbehaLibrary library) =>
{
    try
    {
        return Results.Ok(await library.GetPageAsync(section ?? "audio", path, context.RequestAborted));
    }
    catch (ArgumentException)
    {
        return Results.BadRequest(new { error = "invalid_hymn_path" });
    }
    catch (HttpRequestException)
    {
        return Results.Json(new { error = "hymn_source_unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException) when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.Json(new { error = "hymn_source_timeout" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).RequireRateLimiting("hymns");

app.MapGet("/api/hymns/recording", async (string? path, int? id, HttpContext context, TasbehaLibrary library) =>
{
    if (string.IsNullOrWhiteSpace(path) || id is null or <= 0)
        return Results.BadRequest(new { error = "invalid_recording" });
    try
    {
        var url = await library.GetRecordingUrlAsync(path, id.Value, context.RequestAborted);
        return url is null ? Results.NotFound(new { error = "recording_not_found" }) : Results.Ok(new { url });
    }
    catch (HttpRequestException)
    {
        return Results.Json(new { error = "hymn_source_unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException) when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.Json(new { error = "hymn_source_timeout" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).RequireRateLimiting("hymns");

app.MapGet("/api/church-content/{service}", async (string service, string? path, HttpContext context, ChurchContentLibrary library) =>
{
    try
    {
        return Results.Ok(await library.GetPageAsync(service, path, context.RequestAborted));
    }
    catch (ArgumentException)
    {
        return Results.BadRequest(new { error = "invalid_church_content_path" });
    }
    catch (HttpRequestException)
    {
        return Results.Json(new { error = "church_content_source_unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException) when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.Json(new { error = "church_content_source_timeout" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).RequireRateLimiting("api");

app.MapGet("/api/church-content/audio", async (string? source, HttpContext context, LegacyAudioPlaybackService playback, ILogger<LegacyAudioPlaybackService> logger) =>
{
    if (!LegacyAudioPlaybackService.IsSupportedSource(source))
        return Results.BadRequest(new { error = "unsupported_audio_source" });
    try
    {
        var filePath = await playback.ConvertToMp3Async(source!, context.RequestAborted);
        return new TemporaryAudioFileResult(filePath);
    }
    catch (ArgumentException)
    {
        return Results.BadRequest(new { error = "unsupported_audio_source" });
    }
    catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or TimeoutException or System.ComponentModel.Win32Exception or InvalidOperationException)
    {
        logger.LogWarning(ex, "Could not prepare legacy church audio for playback.");
        return Results.Json(new { error = "church_audio_unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (TaskCanceledException) when (!context.RequestAborted.IsCancellationRequested)
    {
        return Results.Json(new { error = "church_audio_timeout" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).RequireRateLimiting("church-audio");

app.MapGet("/api/bible-commentary", async (BibleCommentaryService commentary, CancellationToken ct) =>
{
    try
    {
        return Results.Ok(new { title = "تفسير الكتاب المقدس", books = await commentary.GetBooksAsync(ct) });
    }
    catch (HttpRequestException)
    {
        return Results.Json(new { error = "commentary_unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/bible-commentary/{id}", async (string id, BibleCommentaryService commentary, CancellationToken ct) =>
{
    try
    {
        var bytes = await commentary.GetPdfAsync(id, ct);
        return bytes is null ? Results.NotFound() : Results.File(bytes, "application/pdf", enableRangeProcessing: false);
    }
    catch (HttpRequestException)
    {
        return Results.Json(new { error = "commentary_unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

// ---------- القارئ (صفحات المواقع الكنسية) ----------
app.MapGet("/api/reader", async (string u, ReaderService reader, CancellationToken ct) =>
{
    try
    {
        var page = await reader.GetAsync(u, ct);
        return page == null ? Results.NotFound(new { error = "unavailable" }) : Results.Json(page);
    }
    catch (OperationCanceledException) { return Results.StatusCode(499); }
    catch { return Results.NotFound(new { error = "unavailable" }); }
}).RequireRateLimiting("api");

app.MapGet("/api/synaxarium", async (int month, int day, ReaderService reader, CancellationToken ct) =>
{
    try
    {
        var url = await reader.ResolveSynaxariumAsync(month, day, ct);
        return url == null ? Results.NotFound() : Results.Json(new { url });
    }
    catch (OperationCanceledException) { return Results.StatusCode(499); }
    catch { return Results.NotFound(); }
}).RequireRateLimiting("api");

app.MapGet("/api/praises", async (string? q, ReaderService reader, CancellationToken ct) =>
{
    try
    {
        var (total, items) = await reader.SearchPraisesAsync(q, ct);
        return Results.Json(new { total, items });
    }
    catch (OperationCanceledException) { return Results.StatusCode(499); }
    catch { return Results.Json(new { total = 0, items = Array.Empty<PraiseItem>() }); }
}).RequireRateLimiting("api");

// ---------- الصحة والحالة ----------
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    pages = store.PageCount,
    chunks = store.ChunkCount,
    crawling = crawler.Status.Running,
    time = DateTime.UtcNow
}));

// ---------- حالة المكتبة ----------
app.MapGet("/api/status", () => Results.Json(new
{
    pages = store.PageCount,
    chunks = store.ChunkCount,
    crawling = crawler.Status.Running
}));

// ---------- الإدارة ----------
app.MapGet("/api/admin/status", (HttpContext c) =>
    IsAdmin(c)
        ? Results.Json(new { status = crawler.Status, pages = store.PageCount, chunks = store.ChunkCount })
        : Results.Unauthorized());

app.MapPost("/api/admin/crawl", (HttpContext c, CrawlRequest r) =>
{
    if (!IsAdmin(c)) return Results.Unauthorized();

    bool started;
    if (string.IsNullOrWhiteSpace(r.Url))
    {
        started = crawler.StartConfiguredSites();
    }
    else
    {
        if (!Uri.TryCreate(r.Url, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https"))
            return Results.BadRequest(new { error = "invalid url" });
        started = crawler.StartUrl(u.ToString(), r.Name, r.MaxPages);
    }
    return started ? Results.Accepted() : Results.Conflict(new { error = "already running" });
});

app.MapPost("/api/admin/stop", (HttpContext c) =>
{
    if (!IsAdmin(c)) return Results.Unauthorized();
    crawler.Stop();
    return Results.Ok();
});

// أول تشغيل: لو المكتبة فاضية ابدأ تجميع المواقع تلقائي
if (kopt.AutoCrawlOnStart && store.ChunkCount == 0 && kopt.Sites.Count > 0)
    crawler.StartConfiguredSites();

app.Run();
