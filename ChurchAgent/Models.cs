namespace ChurchAgent;

public record ChatMessage(string Role, string Content);
public record ChatRequest(List<ChatMessage>? Messages, string? Lang);
public record CrawlRequest(string? Url, string? Name, int? MaxPages);
public record SearchHit(string Title, string Url, string Text, double Score);

public class Chunk
{
    public string Site { get; set; } = "";
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
}

public class AnthropicOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "claude-sonnet-5-5";
    public int MaxTokens { get; set; } = 2000;
}

public class SiteOptions
{
    public string Name { get; set; } = "";
    public List<string> StartUrls { get; set; } = new();
    public int? MaxPages { get; set; }
}

public class KnowledgeOptions
{
    public bool AutoCrawlOnStart { get; set; } = true;
    public int MaxPagesPerSite { get; set; } = 300;
    public int DelayMs { get; set; } = 500;
    public int ChunkChars { get; set; } = 1100;
    public int TopK { get; set; } = 6;
    public double MinScore { get; set; } = 3.0;
    public string AdminKey { get; set; } = "";
    public List<SiteOptions> Sites { get; set; } = new();
}

public class CrawlStatus
{
    public bool Running { get; set; }
    public string Site { get; set; } = "";
    public string Current { get; set; } = "";
    public int Pages { get; set; }
    public int Queued { get; set; }
    public string? Error { get; set; }
}

public interface IChatService
{
    bool HasKey { get; }
    Task RunAsync(IReadOnlyList<ChatMessage> history, string lang, Func<object, Task> emit, CancellationToken ct);
}

public class GeminiOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gemini-3.8-flash";
    public int MaxTokens { get; set; } = 8192;
}

public class GoogleOptions
{
    public string ClientId { get; set; } = "";
}

public sealed record GoogleAuthRequest(string? Credential);
