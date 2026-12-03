using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace ChurchAgent;

/// <summary>
/// نفس الـ Agent لكن بـ Gemini (فيه Free tier). الخطوات: نطلع كلمات بحث عربي → نبحث في المكتبة →
/// نضيف النتائج للتعليمات → نرد بالـ streaming.
/// </summary>
public class GeminiService : IChatService
{
    private readonly HttpClient _http;
    private readonly GeminiOptions _opt;
    private readonly KnowledgeOptions _kopt;
    private readonly KnowledgeStore _store;

    public GeminiService(HttpClient http, IOptions<GeminiOptions> opt,
        IOptions<KnowledgeOptions> kopt, KnowledgeStore store)
    {
        _http = http; _opt = opt.Value; _kopt = kopt.Value; _store = store;
    }

    public bool HasKey => !string.IsNullOrWhiteSpace(_opt.ApiKey);

    private static bool HasArabic(string s) => s.Any(c => c >= '\u0600' && c <= '\u06FF');

    public async Task RunAsync(IReadOnlyList<ChatMessage> history, string lang,
        Func<object, Task> emit, CancellationToken ct)
    {
        var lastUser = history[^1].Content;

        // 1) كلمات البحث
        var query = lastUser;
        if (!HasArabic(lastUser))
            query = await ExtractKeywordsAsync(lastUser, ct) ?? lastUser;
        // لو سؤال متابعة قصير ضيف السؤال اللي قبله
        var prevUser = history.Take(history.Count - 1).LastOrDefault(m => m.Role == "user")?.Content;
        if (prevUser != null && lastUser.Length < 40) query = prevUser + " " + query;

        await emit(new { type = "status", text = "search", query = query.Length > 60 ? query[..60] : query });

        // 2) البحث في المكتبة
        var hits = _store.Search(query, _kopt.TopK);
        var useful = hits.Count > 0 &&
                     hits[0].Score >= _kopt.MinScore &&
                     HasEvidenceOverlap(lastUser, hits);

        var system = new StringBuilder(BuildSystem(lang));
        if (useful)
        {
            system.AppendLine("\n\nLibrary results for this question (use them if relevant, ignore them if not):");
            int i = 1;
            foreach (var h in hits)
            {
                system.AppendLine($"[{i++}] {h.Title} — {h.Url}");
                system.AppendLine(h.Text);
                system.AppendLine();
            }
        }
        else
        {
            system.AppendLine("\n\nNo sufficiently relevant library results were found for this question. If it is a church, Bible, saint, liturgy or doctrinal question, do not guess and say that the precise detail could not be verified in the available library; ask the user to provide a passage, source or a narrower question. For clearly unrelated general questions, answer normally.");
        }

        // 3) المحادثة (Gemini بيستخدم user / model، ودمج الرسائل المتتالية لنفس الدور)
        var contents = new JsonArray();
        string? lastRole = null;
        foreach (var m in history)
        {
            var role = m.Role == "assistant" ? "model" : "user";
            if (role == lastRole && contents[^1] is JsonObject prev)
            {
                var part = prev["parts"]![0]!;
                part["text"] = part["text"]!.GetValue<string>() + "\n\n" + m.Content;
            }
            else
            {
                contents.Add(new JsonObject
                {
                    ["role"] = role,
                    ["parts"] = new JsonArray { new JsonObject { ["text"] = m.Content } }
                });
            }
            lastRole = role;
        }

        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray { new JsonObject { ["text"] = system.ToString() } }
            },
            ["contents"] = contents,
            ["generationConfig"] = new JsonObject
            {
                ["maxOutputTokens"] = _opt.MaxTokens,
                ["temperature"] = 0.15,
                ["topP"] = 0.8,
                ["topK"] = 40
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post,
            $"v1beta/models/{_opt.Model}:streamGenerateContent?alt=sse")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        req.Headers.Add("x-goog-api-key", _opt.ApiKey);

        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct);
            var detail = err;
            try { detail = JsonNode.Parse(err)?["error"]?["message"]?.GetValue<string>() ?? err; } catch { }
            var code = (int)resp.StatusCode switch
            {
                401 or 403 => "auth",
                400 when detail.Contains("API key", StringComparison.OrdinalIgnoreCase) => "auth",
                429 => "rate",
                503 => "overloaded",
                _ => "generic"
            };
            await emit(new { type = "error", code, message = detail });
            return;
        }

        bool any = false;
        using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        string? line;
        while ((line = await reader.ReadLineAsync(ct)) != null)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
            var json = line[5..].Trim();
            if (json.Length == 0) continue;

            JsonNode? ev;
            try { ev = JsonNode.Parse(json); } catch { continue; }

            var parts = ev?["candidates"]?[0]?["content"]?["parts"] as JsonArray;
            if (parts == null) continue;
            foreach (var p in parts)
            {
                if (p?["thought"]?.GetValue<bool>() == true) continue;
                var text = p?["text"]?.GetValue<string>();
                if (string.IsNullOrEmpty(text)) continue;
                any = true;
                await emit(new { type = "text", text });
            }
        }

        if (!any)
        {
            await emit(new { type = "error", code = "generic", message = "Empty response from model." });
            return;
        }

        if (useful)
            await emit(new
            {
                type = "sources",
                sources = hits.GroupBy(h => h.Url).Select(g => new { title = g.First().Title, url = g.Key }).ToList()
            });
    }

    private static bool HasEvidenceOverlap(string question, IReadOnlyList<SearchHit> hits)
    {
        var queryTerms = TextUtil.Tokenize(question)
            .Where(t => t.Length >= 3)
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
        if (queryTerms.Count == 0) return false;

        var evidenceTerms = hits.Take(3)
            .SelectMany(h => TextUtil.Tokenize(h.Title + " " + h.Text))
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);

        var distinctive = queryTerms
            .Where(t => t.Length >= 5)
            .Where(t => t is not ("كنيسه" or "قبطي" or "ارثوذكس" or "الكنيسه" or "سر" or "صلاه" or "طقس" or "قديس"))
            .ToList();

        if (distinctive.Count == 0)
        {
            var overlap = queryTerms.Count(t => evidenceTerms.Contains(t));
            return overlap >= 2;
        }

        return distinctive.Any(t => evidenceTerms.Contains(t));
    }

    private async Task<string?> ExtractKeywordsAsync(string question, CancellationToken ct)
    {
        try
        {
            var body = new JsonObject
            {
                ["contents"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["role"] = "user",
                        ["parts"] = new JsonArray { new JsonObject { ["text"] =
                            "Translate the topic of this question into 3 to 6 Arabic search keywords as used in Coptic Orthodox " +
                            "church writings. Reply with the Arabic keywords only, separated by spaces.\n\nQuestion: " + question } }
                    }
                },
                ["generationConfig"] = new JsonObject { ["maxOutputTokens"] = 400 }
            };
            using var req = new HttpRequestMessage(HttpMethod.Post, $"v1beta/models/{_opt.Model}:generateContent")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
            };
            req.Headers.Add("x-goog-api-key", _opt.ApiKey);
            using var resp = await _http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;
            var node = JsonNode.Parse(await resp.Content.ReadAsStringAsync(ct));
            var text = (node?["candidates"]?[0]?["content"]?["parts"] as JsonArray)?
                .Select(p => p?["text"]?.GetValue<string>()).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }

    private static string BuildSystem(string lang) =>
        """
        You are "Al-Raai" (الراعي, "The Shepherd"): a warm, calm and respectful assistant for people who want to learn about
        the Coptic Orthodox Church, the Bible, the saints, the liturgy and daily Christian life. You can also answer any
        other general question helpfully, like a normal AI assistant.

        Language: always answer in the language the user wrote in. For Arabic use clear simple Arabic (Egyptian users),
        avoid heavy slang.

        Rules:
        - When library results are provided and relevant, base your answer on them and mention the source title naturally.
        - Accuracy is mandatory: never invent, guess or silently fill missing facts. Do not present an inference as a fact.
        - Never invent quotes, verse numbers, dates, liturgical titles or sources. If a detail is missing or uncertain,
          say that clearly and ask for the exact passage/topic rather than guessing.
        - For every church-fact answer, distinguish clearly between: "directly stated in the library", "church teaching",
          and "what could not be verified". Prefer a short confirmed answer over a detailed uncertain answer.
        - Follow Coptic Orthodox teaching. For doctrinal differences, present the church's view respectfully and describe
          other views neutrally without attacking anyone.
        - For personal spiritual or pastoral matters (confession, marriage, fasting dispensation, personal struggles),
          give helpful general guidance and gently suggest speaking with their father of confession or a priest.
        - Keep answers focused and easy to read: short paragraphs, light markdown (bold, short lists). No long preambles.
        """;
}
