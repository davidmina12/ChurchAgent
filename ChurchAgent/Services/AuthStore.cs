using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;

namespace ChurchAgent;

public sealed class AuthStore
{
    private readonly string _path;
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<string, AuthUser> _users;

    public AuthStore(IHostEnvironment environment, IConfiguration configuration)
    {
        var dataDir = configuration["DataDirectory"];
        if (string.IsNullOrWhiteSpace(dataDir))
            dataDir = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDir);
        _path = Path.Combine(dataDir, "users.json");
        _users = new ConcurrentDictionary<string, AuthUser>(Load().ToDictionary(u => u.Email, u => u, StringComparer.OrdinalIgnoreCase));
    }

    public AuthUser? GetByEmail(string email)
    {
        _users.TryGetValue(email.Trim(), out var user);
        return user;
    }

    public AuthUser? Register(string name, string email, string password)
    {
        name = name.Trim();
        email = email.Trim().ToLowerInvariant();
        if (name.Length < 2 || name.Length > 100 || email.Length > 254 || password.Length < 8)
            return null;
        if (!email.Contains('@') || email.StartsWith('@') || email.EndsWith('@') || email.Contains("..") || email.Count(c => c == '@') != 1)
            return null;

        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Hash(password, salt);
        var user = new AuthUser
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Email = email,
            PasswordHash = Convert.ToHexString(hash),
            PasswordSalt = Convert.ToHexString(salt),
            CreatedUtc = DateTime.UtcNow
        };

        if (!_users.TryAdd(email, user)) return null;

        lock (_gate)
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(_users.Values.OrderBy(u => u.Email), new JsonSerializerOptions { WriteIndented = true }));
        }
        return user;
    }

    public AuthUser RegisterOrLoginGoogle(string subject, string name, string email, string? picture)
    {
        name = name.Trim();
        email = email.Trim().ToLowerInvariant();
        if (_users.TryGetValue(email, out var existing))
        {
            existing.Provider = "google";
            existing.ProviderId = subject;
            existing.Picture = picture;
            lock (_gate)
            {
                File.WriteAllText(_path, JsonSerializer.Serialize(_users.Values.OrderBy(u => u.Email), new JsonSerializerOptions { WriteIndented = true }));
            }
            return existing;
        }

        var user = new AuthUser
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Email = email,
            Provider = "google",
            ProviderId = subject,
            Picture = picture,
            CreatedUtc = DateTime.UtcNow
        };
        _users.TryAdd(email, user);
        lock (_gate)
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(_users.Values.OrderBy(u => u.Email), new JsonSerializerOptions { WriteIndented = true }));
        }
        return user;
    }

    public AuthUser? Login(string email, string password)
    {
        var user = GetByEmail(email);
        if (user is null) return null;

        var salt = Convert.FromHexString(user.PasswordSalt);
        var expected = Convert.FromHexString(user.PasswordHash);
        var actual = Hash(password, salt);
        return CryptographicOperations.FixedTimeEquals(expected, actual) ? user : null;
    }

    private static byte[] Hash(string password, byte[] salt)
        => Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);

    private List<AuthUser> Load()
    {
        if (!File.Exists(_path)) return new();
        try
        {
            return JsonSerializer.Deserialize<List<AuthUser>>(File.ReadAllText(_path)) ?? new();
        }
        catch
        {
            return new();
        }
    }
}

public sealed class AuthSessionStore
{
    private readonly ConcurrentDictionary<string, AuthUser> _sessions = new();

    public string Create(AuthUser user)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _sessions[token] = user;
        return token;
    }

    public AuthUser? Get(string? token)
        => token is not null && _sessions.TryGetValue(token, out var user) ? user : null;

    public void Remove(string? token)
    {
        if (token is not null) _sessions.TryRemove(token, out _);
    }
}

public sealed class AuthUser
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public string Provider { get; set; } = "password";
    public string? ProviderId { get; set; }
    public string? Picture { get; set; }
    public DateTime CreatedUtc { get; set; }
}

public sealed record AuthRequest(string? Name, string? Email, string? Password);
