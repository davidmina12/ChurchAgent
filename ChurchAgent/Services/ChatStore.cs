using System.Text.Json;

namespace ChurchAgent;

public sealed class ChatStore
{
    private readonly string _directory;
    private readonly object _gate = new();

    public ChatStore(IHostEnvironment environment, IConfiguration configuration)
    {
        _directory = configuration["DataDirectory"] is { Length: > 0 } data
            ? data
            : Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(_directory);
    }

    public List<SavedChat> Get(string userId)
    {
        lock (_gate)
        {
            var path = PathFor(userId);
            if (!File.Exists(path)) return new();
            try
            {
                return JsonSerializer.Deserialize<List<SavedChat>>(File.ReadAllText(path)) ?? new();
            }
            catch { return new(); }
        }
    }

    public void Save(string userId, IReadOnlyList<SavedChat> chats)
    {
        lock (_gate)
        {
            var path = PathFor(userId);
            var selected = chats.Take(60).ToList();
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(selected, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, path, overwrite: true);
        }
    }

    public void Delete(string userId)
    {
        lock (_gate)
        {
            var path = PathFor(userId);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private string PathFor(string userId)
    {
        var safeId = string.Concat(userId.Where(char.IsLetterOrDigit)).Trim();
        if (safeId.Length == 0) safeId = "invalid";
        return Path.Combine(_directory, $"chats-{safeId}.json");
    }
}

public sealed class SavedChat
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public long Updated { get; set; }
    public List<SavedChatMessage> Messages { get; set; } = new();
}

public sealed class SavedChatMessage
{
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
    public List<SearchHit>? Sources { get; set; }
}
