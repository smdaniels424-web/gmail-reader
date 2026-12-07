using System.Text.Json;
using GmailReader.Gmail;

namespace GmailReader;

/// <summary>The few app-wide settings, saved as JSON next to the account list.</summary>
public sealed class AppSettings
{
    static string FilePath => Path.Combine(AppPaths.DataFolder, "settings.json");

    public string DownloadFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Gmail Attachments");
    public int CheckEveryMinutes { get; set; } = 2;
    public bool HideQuotedText { get; set; } = true;
    public bool AnnounceNewMail { get; set; } = true;
    /// <summary>Show your sent messages that haven't had a reply in the inbox, for this many days.</summary>
    public bool ShowAwaitingReply { get; set; } = true;
    public int AwaitingReplyDays { get; set; } = 14;

    public static AppSettings Current { get; private set; } = Load();

    static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (JsonException) { }
        return new();
    }

    public void Save() =>
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}
