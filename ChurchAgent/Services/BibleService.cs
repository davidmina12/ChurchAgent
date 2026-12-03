using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ChurchAgent;

public record BibleHit(int B, int C, int V, string Text);

/// <summary>
/// الكتاب المقدس (فان دايك - ملكية عامة). بيتحمّل أول مرة من مصدر مفتوح ويتخزن في App_Data/bible-ar.json
/// وبعدها بيشتغل بدون نت. ممكن كمان تحط الملف بنفسك (بصيغة JSON معروفة) من غير تحميل.
/// </summary>
public class BibleService
{
    public static readonly (string Ar, string En)[] Books =
    {
        ("التكوين","Genesis"),("الخروج","Exodus"),("اللاويين","Leviticus"),("العدد","Numbers"),("التثنية","Deuteronomy"),
        ("يشوع","Joshua"),("القضاة","Judges"),("راعوث","Ruth"),("صموئيل الأول","1 Samuel"),("صموئيل الثاني","2 Samuel"),
        ("الملوك الأول","1 Kings"),("الملوك الثاني","2 Kings"),("أخبار الأيام الأول","1 Chronicles"),("أخبار الأيام الثاني","2 Chronicles"),
        ("عزرا","Ezra"),("نحميا","Nehemiah"),("أستير","Esther"),("أيوب","Job"),("المزامير","Psalms"),("الأمثال","Proverbs"),
        ("الجامعة","Ecclesiastes"),("نشيد الأنشاد","Song of Songs"),("إشعياء","Isaiah"),("إرميا","Jeremiah"),("مراثي إرميا","Lamentations"),
        ("حزقيال","Ezekiel"),("دانيال","Daniel"),("هوشع","Hosea"),("يوئيل","Joel"),("عاموس","Amos"),("عوبديا","Obadiah"),
        ("يونان","Jonah"),("ميخا","Micah"),("ناحوم","Nahum"),("حبقوق","Habakkuk"),("صفنيا","Zephaniah"),("حجي","Haggai"),
        ("زكريا","Zechariah"),("ملاخي","Malachi"),
        ("متى","Matthew"),("مرقس","Mark"),("لوقا","Luke"),("يوحنا","John"),("أعمال الرسل","Acts"),("رومية","Romans"),
        ("كورنثوس الأولى","1 Corinthians"),("كورنثوس الثانية","2 Corinthians"),("غلاطية","Galatians"),("أفسس","Ephesians"),
        ("فيلبي","Philippians"),("كولوسي","Colossians"),("تسالونيكي الأولى","1 Thessalonians"),("تسالونيكي الثانية","2 Thessalonians"),
        ("تيموثاوس الأولى","1 Timothy"),("تيموثاوس الثانية","2 Timothy"),("تيطس","Titus"),("فليمون","Philemon"),
        ("العبرانيين","Hebrews"),("يعقوب","James"),("بطرس الأولى","1 Peter"),("بطرس الثانية","2 Peter"),
        ("يوحنا الأولى","1 John"),("يوحنا الثانية","2 John"),("يوحنا الثالثة","3 John"),("يهوذا","Jude"),("رؤيا يوحنا","Revelation")
    };

    private static readonly string[] DefaultUrls =
    {
        "https://raw.githubusercontent.com/midvash/bible-data/main/versions/ar/svd/svd.json",
        "https://cdn.jsdelivr.net/gh/midvash/bible-data@main/versions/ar/svd/svd.json",
        "https://raw.githubusercontent.com/thiagobodruk/bible/master/json/ar_svd.json",
        "https://cdn.jsdelivr.net/gh/thiagobodruk/bible@master/json/ar_svd.json"
    };

    private readonly IHttpClientFactory _factory;
    private readonly IConfiguration _cfg;
    private readonly ILogger<BibleService> _log;
    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private string[][][]? _data;
    private string[]? _norm;                       // نص مطبّع لكل آية للبحث
    private (int B, int C, int V)[]? _index;

    public string? Error { get; private set; }
    public bool Ready => _data != null;

    public BibleService(IHttpClientFactory factory, IHostEnvironment env, IConfiguration cfg, ILogger<BibleService> log)
    {
        _factory = factory;
        _cfg = cfg;
        _log = log;
        var dataDir = cfg["DataDirectory"];
        if (string.IsNullOrWhiteSpace(dataDir)) dataDir = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDir);
        _path = Path.Combine(dataDir, "bible-ar.json");
    }

    public async Task<bool> EnsureAsync(CancellationToken ct)
    {
        if (_data != null) return true;
        await _gate.WaitAsync(ct);
        try
        {
            if (_data != null) return true;

            // 1) الملف المحلي
            if (File.Exists(_path))
            {
                try
                {
                    var parsed = Parse(await File.ReadAllTextAsync(_path, ct));
                    if (parsed != null) { Set(parsed); return true; }
                    Error = "ملف bible-ar.json موجود لكن صيغته غير مفهومة.";
                }
                catch (Exception ex) { Error = ex.Message; }
            }

            // 2) التحميل من مصادر مفتوحة
            var urls = _cfg.GetSection("Bible:Urls").Get<string[]>() is { Length: > 0 } u ? u : DefaultUrls;
            var http = _factory.CreateClient("bible");
            foreach (var url in urls)
            {
                try
                {
                    var json = await http.GetStringAsync(url, ct);
                    var parsed = Parse(json);
                    if (parsed == null) continue;

                    Set(parsed);
                    try
                    {
                        var tmp = _path + ".tmp";
                        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(parsed), ct);
                        File.Move(tmp, _path, overwrite: true);
                    }
                    catch (Exception ex) { _log.LogWarning(ex, "Could not cache Bible file"); }
                    Error = null;
                    return true;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { _log.LogWarning("Bible download failed from {Url}: {Msg}", url, ex.Message); }
            }

            Error = "تعذّر تحميل نص الكتاب المقدس. تأكد من الاتصال بالإنترنت أو ضع الملف يدويًا في App_Data/bible-ar.json.";
            return false;
        }
        finally { _gate.Release(); }
    }

    private void Set(string[][][] data)
    {
        _data = data;
        var norm = new List<string>();
        var idx = new List<(int, int, int)>();
        for (int b = 0; b < data.Length; b++)
            for (int c = 0; c < data[b].Length; c++)
                for (int v = 0; v < data[b][c].Length; v++)
                {
                    norm.Add(TextUtil.Normalize(data[b][c][v]));
                    idx.Add((b + 1, c + 1, v + 1));
                }
        _norm = norm.ToArray();
        _index = idx.ToArray();
    }

    /// <summary>يقبل صيغتين شائعتين: {books:[{chapters:[{verses:[{text}]}]}]} أو [{chapters:[[".."]]}]</summary>
    private static string[][][]? Parse(string json)
    {
        json = json.TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        var node = JsonNode.Parse(json);
        var booksArr = node as JsonArray ?? (node as JsonObject)?["books"] as JsonArray;
        if (booksArr == null) return null;

        var result = new List<string[][]>();
        foreach (var b in booksArr)
        {
            var chaptersNode = (b as JsonObject)?["chapters"] as JsonArray ?? b as JsonArray;
            if (chaptersNode == null) return null;

            var chapters = new List<string[]>();
            foreach (var ch in chaptersNode)
            {
                var versesNode = ch as JsonArray ?? (ch as JsonObject)?["verses"] as JsonArray;
                if (versesNode == null) return null;

                var verses = new List<string>();
                foreach (var v in versesNode)
                {
                    string? text = null;
                    if (v is JsonValue jv) jv.TryGetValue(out text);
                    else if (v is JsonObject jo && jo["text"] is JsonValue tv) tv.TryGetValue(out text);
                    verses.Add((text ?? "").Trim());
                }
                chapters.Add(verses.ToArray());
            }
            result.Add(chapters.ToArray());
        }
        return result.Count == 66 ? result.ToArray() : null;
    }

    public int ChapterCount(int book) =>
        _data != null && book >= 1 && book <= _data.Length ? _data[book - 1].Length : 0;

    public string[]? Chapter(int book, int chapter)
    {
        if (_data == null || book < 1 || book > _data.Length) return null;
        var chs = _data[book - 1];
        return chapter >= 1 && chapter <= chs.Length ? chs[chapter - 1] : null;
    }

    public (int Total, List<BibleHit> Hits) Search(string q, int limit = 80)
    {
        if (_data == null || _norm == null || _index == null) return (0, new());
        var tokens = TextUtil.Normalize(q).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return (0, new());

        var hits = new List<BibleHit>();
        int total = 0;
        for (int i = 0; i < _norm.Length; i++)
        {
            var s = _norm[i];
            bool all = true;
            foreach (var t in tokens)
                if (!s.Contains(t, StringComparison.Ordinal)) { all = false; break; }
            if (!all) continue;

            total++;
            if (hits.Count < limit)
            {
                var (b, c, v) = _index[i];
                hits.Add(new BibleHit(b, c, v, _data[b - 1][c - 1][v - 1]));
            }
        }
        return (total, hits);
    }
}
