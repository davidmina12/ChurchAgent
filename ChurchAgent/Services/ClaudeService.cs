using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace ChurchAgent;

/// <summary>
/// الـ Agent: بيكلم Claude API بالـ streaming، ولو احتاج معلومة كنسية بيستخدم أداة
/// search_church_library للبحث في المكتبة اللي اتجمعت من المواقع.
/// </summary>
public class ClaudeService : IChatService
{
    private const int MaxTurns = 4;

    private readonly HttpClient _http;
    private readonly AnthropicOptions _opt;
    private readonly KnowledgeOptions _kopt;
    private readonly KnowledgeStore _store;

    public ClaudeService(HttpClient http, IOptions<AnthropicOptions> opt,
        IOptions<KnowledgeOptions> kopt, KnowledgeStore store)
    {
        _http = http;
        _opt = opt.Value;
        _kopt = kopt.Value;
        _store = store;
    }

    public bool HasKey => !string.IsNullOrWhiteSpace(_opt.ApiKey);

    private sealed class Block
    {
        public string Type = "";
        public string Id = "";
        public string Name = "";
        public StringBuilder Text = new();
        public StringBuilder Json = new();
    }

    public async Task RunAsync(IReadOnlyList<ChatMessage> history, string lang,
        Func<object, Task> emit, CancellationToken ct)
    {
        var messages = new JsonArray();
        foreach (var m in history)
            messages.Add(new JsonObject { ["role"] = m.Role, ["content"] = m.Content });

        var sources = new Dictionary<string, string>(); // url -> title

        for (int turn = 0; turn < MaxTurns; turn++)
        {
            var body = new JsonObject
            {
                ["model"] = _opt.Model,
                ["max_tokens"] = _opt.MaxTokens,
                ["stream"] = true,
                ["system"] = BuildSystem(lang),
                ["messages"] = messages.DeepClone()
            };
            // آخر دور من غير أدوات عشان نضمن إجابة نهائية
            if (turn < MaxTurns - 1) body["tools"] = Tools();

            using var req = new HttpRequestMessage(HttpMethod.Post, "v1/messages")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
            };
            req.Headers.Add("x-api-key", _opt.ApiKey);
            req.Headers.Add("anthropic-version", "2023-06-01");

            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode)
            {
                var err = await resp.Content.ReadAsStringAsync(ct);
                var code = (int)resp.StatusCode switch
                {
                    401 or 403 => "auth",
                    429 => "rate",
                    529 => "overloaded",
                    _ => "generic"
                };
                var detail = err;
                try { detail = JsonNode.Parse(err)?["error"]?["message"]?.GetValue<string>() ?? err; } catch { }
                await emit(new { type = "error", code, message = detail });
                return;
            }

            var blocks = new Dictionary<int, Block>();
            string? stop = null;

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
                if (ev == null) continue;

                switch (ev["type"]?.GetValue<string>())
                {
                    case "content_block_start":
                    {
                        var idx = ev["index"]!.GetValue<int>();
                        var cb = ev["content_block"]!;
                        var blk = new Block { Type = cb["type"]!.GetValue<string>() };
                        if (blk.Type == "tool_use")
                        {
                            blk.Id = cb["id"]!.GetValue<string>();
                            blk.Name = cb["name"]!.GetValue<string>();
                        }
                        blocks[idx] = blk;
                        break;
                    }
                    case "content_block_delta":
                    {
                        var idx = ev["index"]!.GetValue<int>();
                        var d = ev["delta"]!;
                        if (!blocks.TryGetValue(idx, out var blk)) break;
                        var dt = d["type"]?.GetValue<string>();
                        if (dt == "text_delta")
                        {
                            var t = d["text"]!.GetValue<string>();
                            blk.Text.Append(t);
                            await emit(new { type = "text", text = t });
                        }
                        else if (dt == "input_json_delta")
                        {
                            blk.Json.Append(d["partial_json"]!.GetValue<string>());
                        }
                        break;
                    }
                    case "message_delta":
                        stop = ev["delta"]?["stop_reason"]?.GetValue<string>() ?? stop;
                        break;
                    case "error":
                        await emit(new
                        {
                            type = "error",
                            code = "generic",
                            message = ev["error"]?["message"]?.GetValue<string>() ?? "Error"
                        });
                        return;
                }
            }

            // نرجّع بناء رد المساعد (نص + استدعاءات الأدوات)
            var content = new JsonArray();
            var toolUses = new List<(string Id, string Name, JsonNode Input)>();
            foreach (var kv in blocks.OrderBy(k => k.Key))
            {
                var blk = kv.Value;
                if (blk.Type == "text" && blk.Text.Length > 0)
                {
                    content.Add(new JsonObject { ["type"] = "text", ["text"] = blk.Text.ToString() });
                }
                else if (blk.Type == "tool_use")
                {
                    JsonNode input;
                    try { input = blk.Json.Length > 0 ? JsonNode.Parse(blk.Json.ToString())! : new JsonObject(); }
                    catch { input = new JsonObject(); }

                    content.Add(new JsonObject
                    {
                        ["type"] = "tool_use",
                        ["id"] = blk.Id,
                        ["name"] = blk.Name,
                        ["input"] = input.DeepClone()
                    });
                    toolUses.Add((blk.Id, blk.Name, input));
                }
            }

            if (stop != "tool_use" || toolUses.Count == 0) break;

            messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = content });

            var results = new JsonArray();
            foreach (var tu in toolUses)
            {
                var q = tu.Input is JsonObject o ? o["query"]?.GetValue<string>() ?? "" : "";
                await emit(new { type = "status", text = "search", query = q });

                var hits = _store.Search(q, _kopt.TopK);
                foreach (var h in hits) sources[h.Url] = h.Title;

                results.Add(new JsonObject
                {
                    ["type"] = "tool_result",
                    ["tool_use_id"] = tu.Id,
                    ["content"] = FormatHits(hits)
                });
            }
            messages.Add(new JsonObject { ["role"] = "user", ["content"] = results });
        }

        if (sources.Count > 0)
            await emit(new
            {
                type = "sources",
                sources = sources.Select(s => new { title = s.Value, url = s.Key }).ToList()
            });
    }

    private static string FormatHits(List<SearchHit> hits)
    {
        if (hits.Count == 0) return "No results were found in the library for this query.";
        var sb = new StringBuilder();
        int i = 1;
        foreach (var h in hits)
        {
            sb.AppendLine($"[{i++}] {h.Title}");
            sb.AppendLine($"URL: {h.Url}");
            sb.AppendLine(h.Text);
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static JsonArray Tools() => new()
    {
        new JsonObject
        {
            ["name"] = "search_church_library",
            ["description"] =
                "Search the Coptic Orthodox church library (pages collected from St-Takla.org and St. Mark Church Heliopolis): " +
                "Bible commentaries, church fathers, saints, liturgy, Agpeya, fasts, feasts, doctrine, church history, and more. " +
                "Most of the content is in Arabic, so write the query in Arabic keywords (2-6 words). " +
                "You may call this tool several times with different queries.",
            ["input_schema"] = new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["query"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "Arabic search keywords, e.g. صوم يونان معنى"
                    }
                },
                ["required"] = new JsonArray { "query" }
            }
        }
    };

    private static string BuildSystem(string lang) =>
        """
        You are "Al-Raai" (الراعي, "The Shepherd"): a warm, calm and respectful assistant for people who want to learn about
        the Coptic Orthodox Church, the Bible, the saints, the liturgy and daily Christian life. You can also answer any
        other general question helpfully, like a normal AI assistant.

        Language: always answer in the language the user wrote in. For Arabic, use clear simple Arabic (Egyptian users),
        avoid heavy slang. The interface language right now is
        """ + (lang == "en" ? " English." : " Arabic.") +
        """


        How to work:
        - For anything about the church, faith, Bible, saints, fathers, liturgy, Agpeya, fasts, feasts, church history or
          customs, FIRST call search_church_library (query in Arabic keywords). Call it again with different keywords if
          the first results are weak. Do not write any text before calling a tool.
        - Base your answer on the results. Mention the title of the source naturally when it helps. If the library has
          nothing useful, say so briefly and then answer from general knowledge, making clear it is general knowledge.
        - Never invent quotes, verse numbers, dates or sources. If unsure, say you are unsure.
        - Follow Coptic Orthodox teaching. For doctrine disagreements, present the church's view respectfully and
          explain other views neutrally without attacking anyone.
        - For personal spiritual or pastoral matters (confession, marriage, fasting dispensation, personal struggles),
          give helpful general guidance and gently suggest speaking with their father of confession or a priest.
        - Keep answers focused and easy to read: short paragraphs, light markdown (bold, short lists). No long preambles.
        """;
}
