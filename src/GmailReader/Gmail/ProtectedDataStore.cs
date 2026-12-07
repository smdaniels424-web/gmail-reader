using System.Security.Cryptography;
using System.Text;
using Google.Apis.Json;
using Google.Apis.Util.Store;

namespace GmailReader.Gmail;

/// <summary>
/// Stores Google sign-in tokens on disk encrypted with Windows DPAPI,
/// so only this Windows user account can read them.
/// </summary>
public sealed class ProtectedDataStore : IDataStore
{
    readonly string folder;

    public ProtectedDataStore(string folder) => this.folder = folder;

    string PathFor<T>(string key)
    {
        var safe = string.Concat($"{typeof(T).Name}-{key}".Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
        return Path.Combine(folder, safe + ".bin");
    }

    public Task StoreAsync<T>(string key, T value)
    {
        var json = NewtonsoftJsonSerializer.Instance.Serialize(value);
        var data = ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(PathFor<T>(key), data);
        return Task.CompletedTask;
    }

    public Task<T> GetAsync<T>(string key)
    {
        var path = PathFor<T>(key);
        if (!File.Exists(path)) return Task.FromResult(default(T)!);
        var json = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser));
        return Task.FromResult(NewtonsoftJsonSerializer.Instance.Deserialize<T>(json));
    }

    public Task DeleteAsync<T>(string key)
    {
        File.Delete(PathFor<T>(key));
        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        foreach (var file in Directory.GetFiles(folder, "*.bin")) File.Delete(file);
        return Task.CompletedTask;
    }
}
