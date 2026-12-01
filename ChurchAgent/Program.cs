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
builder.Services.Configure<GoogleOptions>(builder.Configuration.GetSection("Google"));

builder.Services.AddSingleton<KnowledgeStore>();
builder.Services.AddSingleton<CrawlerService>();
builder.Services.AddSingleton<AuthStore>();
builder.Services.AddSingleton<AuthSessionStore>();
builder.Services.AddSingleton<ChatStore>();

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

builder.Services.AddHttpClient("google-auth", c =>
{
    c.BaseAddress = new Uri("https://oauth2.googleapis.com/");
    c.Timeout = TimeSpan.FromSeconds(15);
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
    o.AddPolicy("auth", http => RateLimitPartition.GetFixedWindowLimiter(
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
        "default-src 'self'; img-src 'self' data: https: accounts.google.com; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com https://accounts.google.com; font-src 'self' https://fonts.gstatic.com data:; script-src 'self' https://accounts.google.com; connect-src 'self' https://accounts.google.com; frame-src https://tasbeha.org https://accounts.google.com; base-uri 'self'; form-action 'self'";
    await next();
});

app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();

var kopt = app.Services.GetRequiredService<IOptions<KnowledgeOptions>>().Value;
var store = app.Services.GetRequiredService<KnowledgeStore>();
var crawler = app.Services.GetRequiredService<CrawlerService>();
var authStore = app.Services.GetRequiredService<AuthStore>();
var authSessions = app.Services.GetRequiredService<AuthSessionStore>();
var chatStore = app.Services.GetRequiredService<ChatStore>();
var googleOptions = app.Services.GetRequiredService<IOptions<GoogleOptions>>().Value;

const string authCookie = "ca.auth";

AuthUser? CurrentUser(HttpContext c)
{
    c.Request.Cookies.TryGetValue(authCookie, out var token);
    return authSessions.Get(token);
}

void SetAuthCookie(HttpContext c, AuthUser user)
{
    var token = authSessions.Create(user);
    c.Response.Cookies.Append(authCookie, token, new CookieOptions
    {
        HttpOnly = true,
        Secure = c.Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        IsEssential = true,
        MaxAge = TimeSpan.FromDays(30),
        Path = "/"
    });
}

bool IsAdmin(HttpContext c) =>
    !string.IsNullOrWhiteSpace(kopt.AdminKey) && c.Request.Headers["X-Admin-Key"] == kopt.AdminKey;

// ---------- تسجيل الدخول بحساب Google ----------
app.MapGet("/api/auth/google-config", () => Results.Ok(new
{
    clientId = googleOptions.ClientId
}));

app.MapPost("/api/auth/google", async (HttpContext c, GoogleAuthRequest req, IHttpClientFactory factory) =>
{
    if (string.IsNullOrWhiteSpace(req.Credential) || string.IsNullOrWhiteSpace(googleOptions.ClientId))
        return Results.BadRequest(new { error = "google_not_configured" });

    var http = factory.CreateClient("google-auth");
    using var response = await http.GetAsync($"tokeninfo?id_token={Uri.EscapeDataString(req.Credential)}");
    if (!response.IsSuccessStatusCode)
        return Results.Unauthorized();

    var node = System.Text.Json.Nodes.JsonNode.Parse(await response.Content.ReadAsStringAsync());
    var audience = node?["aud"]?.GetValue<string>();
    var subject = node?["sub"]?.GetValue<string>();
    var email = node?["email"]?.GetValue<string>();
    var name = node?["name"]?.GetValue<string>() ?? email;
    var picture = node?["picture"]?.GetValue<string>();
    var emailVerified = node?["email_verified"]?.GetValue<string>() == "true";

    if (audience != googleOptions.ClientId || string.IsNullOrWhiteSpace(subject) ||
        string.IsNullOrWhiteSpace(email) || !emailVerified)
        return Results.Unauthorized();

    var user = authStore.RegisterOrLoginGoogle(subject, name ?? "Google User", email, picture);
    SetAuthCookie(c, user);
    return Results.Ok(new { authenticated = true, user = new { user.Name, user.Email, user.Picture } });
}).RequireRateLimiting("auth");

// ---------- المحادثات المرتبطه بالحساب ----------
app.MapGet("/api/chats", (HttpContext c) =>
{
    var user = CurrentUser(c);
    return user is null ? Results.Unauthorized() : Results.Ok(chatStore.Get(user.Id));
});

app.MapPut("/api/chats", (HttpContext c, List<SavedChat> chats) =>
{
    var user = CurrentUser(c);
    if (user is null) return Results.Unauthorized();

    foreach (var chat in chats)
    {
        if (string.IsNullOrWhiteSpace(chat.Id) || chat.Messages.Count > 500)
            return Results.BadRequest(new { error = "invalid_chat" });
        foreach (var message in chat.Messages)
        {
            if (message.Role is not ("user" or "assistant") || message.Content.Length > 8000)
                return Results.BadRequest(new { error = "invalid_message" });
        }
    }

    chatStore.Save(user.Id, chats);
    return Results.Ok();
}).RequireRateLimiting("chat");

app.MapDelete("/api/chats", (HttpContext c) =>
{
    var user = CurrentUser(c);
    if (user is null) return Results.Unauthorized();
    chatStore.Delete(user.Id);
    return Results.Ok();
});

// ---------- الحسابات ----------
app.MapGet("/api/auth/session", (HttpContext c) =>
{
    var user = CurrentUser(c);
    return user is null
        ? Results.Ok(new { authenticated = false })
        : Results.Ok(new { authenticated = true, user = new { user.Name, user.Email, user.Picture, user.Provider } });
});

app.MapPost("/api/auth/register", (HttpContext c, AuthRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password) || string.IsNullOrWhiteSpace(req.Name))
        return Results.BadRequest(new { error = "missing_fields" });

    if (req.Password.Length < 8)
        return Results.BadRequest(new { error = "weak_password" });

    var user = authStore.Register(req.Name, req.Email, req.Password);
    if (user is null)
        return Results.Conflict(new { error = req.Email.Trim().Length > 0 && authStore.GetByEmail(req.Email) is not null ? "email_exists" : "invalid_data" });

    SetAuthCookie(c, user);
    return Results.Ok(new { authenticated = true, user = new { user.Name, user.Email } });
}).RequireRateLimiting("auth");

app.MapPost("/api/auth/login", (HttpContext c, AuthRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
        return Results.BadRequest(new { error = "missing_fields" });

    var user = authStore.Login(req.Email, req.Password);
    if (user is null)
        return Results.Unauthorized();

    SetAuthCookie(c, user);
    return Results.Ok(new { authenticated = true, user = new { user.Name, user.Email } });
}).RequireRateLimiting("auth");

app.MapPost("/api/auth/logout", (HttpContext c) =>
{
    c.Request.Cookies.TryGetValue(authCookie, out var token);
    authSessions.Remove(token);
    c.Response.Cookies.Delete(authCookie, new CookieOptions { Path = "/", HttpOnly = true, Secure = c.Request.IsHttps, SameSite = SameSiteMode.Strict });
    return Results.Ok(new { authenticated = false });
});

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
