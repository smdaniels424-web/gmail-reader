namespace GmailReader;

/// <summary>
/// "Gmail Reader" on the desktop. It carries the same shortcut key as <see cref="AppHotkey"/>,
/// so the key starts the app when it isn't running (Windows only honours shortcut keys on
/// desktop and Start menu shortcuts).
/// </summary>
public static class DesktopShortcut
{
    public static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Gmail Reader.lnk");

    /// <summary>Creates the shortcut, or updates its target and key if it's already there.</summary>
    public static void Save(Keys hotkey)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows Script Host isn't available.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic link = shell.CreateShortcut(FilePath);
        link.TargetPath = Application.ExecutablePath;
        link.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
        link.Description = "Accessible Gmail for NVDA and braille";
        link.Hotkey = AppHotkey.ForShortcutFile(hotkey);
        link.Save();
    }

    /// <summary>Keeps the shortcut's key in step with the setting. Does nothing if you deleted the shortcut.</summary>
    public static void UpdateHotkey(Keys hotkey)
    {
        if (!File.Exists(FilePath)) return;
        try { Save(hotkey); }
        catch (Exception) { } // a missing shortcut key isn't worth interrupting anyone over
    }
}
