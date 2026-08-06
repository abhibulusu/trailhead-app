using System.Text.Json;
using TrailheadApi.Models;

namespace TrailheadApi;

// File-backed JSON persistence for the MVP — one users.json holding every user, gym, and
// workout. Reads/writes go through an in-memory list guarded by a semaphore so concurrent
// requests don't corrupt the file; fine at this scale, would need to become a real database
// (SQLite/Postgres) before this sees meaningful concurrent load.
public class UserStore
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly List<User> _users;

    public UserStore(IWebHostEnvironment env)
    {
        var dataDir = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(dataDir);
        _filePath = Path.Combine(dataDir, "users.json");
        _users = Load(_filePath);
    }

    private static List<User> Load(string path)
    {
        if (!File.Exists(path)) return new List<User>();
        var json = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(json)) return new List<User>();
        return JsonSerializer.Deserialize<List<User>>(json) ?? new List<User>();
    }

    private void Persist()
    {
        var json = JsonSerializer.Serialize(_users, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_filePath, json);
    }

    public async Task<User?> FindByEmailAsync(string email)
    {
        await _lock.WaitAsync();
        try { return _users.FirstOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)); }
        finally { _lock.Release(); }
    }

    public async Task<User?> FindByIdAsync(string id)
    {
        await _lock.WaitAsync();
        try { return _users.FirstOrDefault(u => u.Id == id); }
        finally { _lock.Release(); }
    }

    public async Task<User> CreateAsync(string email, string passwordHash)
    {
        await _lock.WaitAsync();
        try
        {
            var user = new User { Id = Guid.NewGuid().ToString("N"), Email = email, PasswordHash = passwordHash };
            _users.Add(user);
            Persist();
            return user;
        }
        finally { _lock.Release(); }
    }

    // Runs `mutate` against the caller's user under the write lock and persists the result —
    // the single choke point every gym/workout write goes through.
    public async Task<bool> MutateAsync(string userId, Action<User> mutate)
    {
        await _lock.WaitAsync();
        try
        {
            var user = _users.FirstOrDefault(u => u.Id == userId);
            if (user is null) return false;
            mutate(user);
            Persist();
            return true;
        }
        finally { _lock.Release(); }
    }
}
