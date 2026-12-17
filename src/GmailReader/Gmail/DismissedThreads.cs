using System.Text.Json;

namespace GmailReader.Gmail;

/// <summary>
/// "Awaiting reply" reminders you've removed with e. Gmail has nothing to archive for these
/// (sent mail isn't in the inbox), so the app remembers them itself.
/// </summary>
public static class DismissedThreads
{
    static string FilePath => Path.Combine(AppPaths.DataFolder, "dismissed.json");
    static HashSet<string>? ids;

    static HashSet<string> Ids
    {
        get
        {
            if (ids is not null) return ids;
            try
            {
                ids = File.Exists(FilePath) ? JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(FilePath)) ?? new() : new();
            }
            catch (JsonException) { ids = new(); }
            return ids;
        }
    }

    public static bool Contains(string threadId) => Ids.Contains(threadId);

    public static void Add(string threadId)
    {
        if (Ids.Add(threadId)) File.WriteAllText(FilePath, JsonSerializer.Serialize(Ids));
    }

    public static void Remove(string threadId)
    {
        if (Ids.Remove(threadId)) File.WriteAllText(FilePath, JsonSerializer.Serialize(Ids));
    }
}
