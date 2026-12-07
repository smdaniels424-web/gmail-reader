using System.Text.Json;
using GmailReader.Gmail;

namespace GmailReader;

/// <summary>The few app-wide settings, saved as JSON next to the account list.</summary>
public sealed class AppSettings
{
    static string FilePath => Path.Combine(AppPaths.DataFolder, "settings.json");

    static string Downloads => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    public string DownloadFolder { get; set; } = Downloads;
    public int CheckEveryMinutes { get; set; } = 2;
    public bool HideQuotedText { get; set; } = true;
    public bool AnnounceNewMail { get; set; } = true;
    /// <summary>Show your sent messages that haven't had a reply in the inbox, for this many days.</summary>
    public bool ShowAwaitingReply { get; set; } = true;
    public int AwaitingReplyDays { get; set; } = 14;
    /// <summary>The key that brings Gmail Reader to the front from anywhere. Keys.None turns it off.</summary>
    public Keys OpenAppHotkey { get; set; } = AppHotkey.Default;
    /// <summary>Set once the desktop shortcut has been made, so it isn't recreated if you delete it.</summary>
    public bool DesktopShortcutCreated { get; set; }

    public static AppSettings Current { get; private set; } = Load();

    static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
                // Early versions saved to a "Gmail Attachments" subfolder by default; use Downloads itself instead.
                if (string.Equals(loaded.DownloadFolder, Path.Combine(Downloads, "Gmail Attachments"), StringComparison.OrdinalIgnoreCase))
                    loaded.DownloadFolder = Downloads;
                return loaded;
            }
        }
        catch (JsonException) { }
        return new();
    }

    public void Save() =>
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}
