using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ChurchAgent;

/// <summary>مكتبة المعرفة: بتخزن مقاطع النصوص وبتدوّر فيها بخوارزمية BM25 (من غير قاعدة بيانات).</summary>
public class KnowledgeStore
{
    private readonly object _gate = new();
    private readonly string _path;
    private readonly ILogger<KnowledgeStore> _log;

    private List<Chunk> _chunks = new();
    private Dictionary<string, List<(int Doc, int Tf)>> _post = new();
    private int[] _len = Array.Empty<int>();
    private double _avg = 1;
    private bool _dirty = true;

    public KnowledgeStore(IWebHostEnvironment env, ILogger<KnowledgeStore> log)
    {
        _log = log;
        var dir = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "library.json");
        Load();
    }

    public int ChunkCount { get { lock (_gate) return _chunks.Count; } }
    public int PageCount { get { lock (_gate) return _chunks.Select(c => c.Url).Distinct().Count(); } }

    private void Load()
    {
        try
        {
            if (!File.Exists(_path)) return;
            var list = JsonSerializer.Deserialize<List<Chunk>>(File.ReadAllText(_path));
            if (list != null) _chunks = list;
            _dirty = true;
            _log.LogInformation("Library loaded: {N} chunks", _chunks.Count);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not load library file");
        }
    }

    public void Save()
    {
        try
        {
            string json;
            lock (_gate) json = JsonSerializer.Serialize(_chunks);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not save library file");
        }
    }

    public void ReplacePage(string site, string url, string title, IEnumerable<string> texts)
    {
        lock (_gate)
        {
            _chunks.RemoveAll(c => c.Url == url);
            foreach (var t in texts)
                _chunks.Add(new Chunk { Site = site, Url = url, Title = title, Text = t });
            _dirty = true;
        }
    }

    private void Rebuild()
    {
        _post = new();
        _len = new int[_chunks.Count];
        long total = 0;

        for (int i = 0; i < _chunks.Count; i++)
        {
            var c = _chunks[i];
            var tokens = TextUtil.Tokenize(c.Title + " " + c.Title + " " + c.Text);
            _len[i] = tokens.Count;
            total += tokens.Count;

            var tf = new Dictionary<string, int>();
            foreach (var t in tokens) tf[t] = tf.GetValueOrDefault(t) + 1;
            foreach (var kv in tf)
            {
                if (!_post.TryGetValue(kv.Key, out var list)) _post[kv.Key] = list = new();
                list.Add((i, kv.Value));
            }
        }

        _avg = _chunks.Count == 0 ? 1 : Math.Max(1, (double)total / _chunks.Count);
        _dirty = false;
    }

    public List<SearchHit> Search(string query, int k)
    {
        lock (_gate)
        {
            if (_dirty) Rebuild();
            var qt = TextUtil.Tokenize(query).Distinct().ToList();
            if (qt.Count == 0 || _chunks.Count == 0) return new();

            const double k1 = 1.5, b = 0.75;
            int n = _chunks.Count;
            var scores = new Dictionary<int, double>();

            foreach (var t in qt)
            {
                if (!_post.TryGetValue(t, out var pl)) continue;
                double idf = Math.Log(1 + (n - pl.Count + 0.5) / (pl.Count + 0.5));
                foreach (var (doc, tf) in pl)
                {
                    double norm = tf * (k1 + 1) / (tf + k1 * (1 - b + b * _len[doc] / _avg));
                    scores[doc] = scores.GetValueOrDefault(doc) + idf * norm;
                }
            }

            var perUrl = new Dictionary<string, int>();
            var res = new List<SearchHit>();
            foreach (var kv in scores.OrderByDescending(s => s.Value))
            {
                var c = _chunks[kv.Key];
                if (perUrl.GetValueOrDefault(c.Url) >= 2) continue;
                perUrl[c.Url] = perUrl.GetValueOrDefault(c.Url) + 1;
                res.Add(new SearchHit(c.Title, c.Url, c.Text, kv.Value));
                if (res.Count >= k) break;
            }
            return res;
        }
    }
}
