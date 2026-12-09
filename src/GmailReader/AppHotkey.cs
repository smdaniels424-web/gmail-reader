namespace GmailReader;

/// <summary>
/// The key that starts Gmail Reader, or brings it forward, from any program. It's the desktop shortcut's
/// key (see <see cref="DesktopShortcut"/>): Windows starts the shortcut, and if the app is already running
/// the new copy tells it to come to the front and quits (see <see cref="Program"/>).
/// </summary>
public static class AppHotkey
{
    public const Keys Default = Keys.Control | Keys.Alt | Keys.Shift | Keys.G;

    /// <summary>A hotkey needs Control or Alt plus one ordinary key, so it can't swallow normal typing.</summary>
    public static bool IsValid(Keys keys)
    {
        var key = keys & Keys.KeyCode;
        if (key is Keys.None or Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin
            or Keys.LControlKey or Keys.RControlKey or Keys.LShiftKey or Keys.RShiftKey or Keys.LMenu or Keys.RMenu)
            return false;
        return keys.HasFlag(Keys.Control) || keys.HasFlag(Keys.Alt);
    }

    /// <summary>The key as it's spoken: "Control+Alt+Shift+G".</summary>
    public static string Describe(Keys keys)
    {
        if (keys == Keys.None) return "None";
        var parts = new List<string>();
        if (keys.HasFlag(Keys.Control)) parts.Add("Control");
        if (keys.HasFlag(Keys.Alt)) parts.Add("Alt");
        if (keys.HasFlag(Keys.Shift)) parts.Add("Shift");
        parts.Add(KeyName(keys & Keys.KeyCode));
        return string.Join("+", parts);
    }

    /// <summary>The same key in the form a Windows shortcut file takes: "CTRL+ALT+SHIFT+G".</summary>
    public static string ForShortcutFile(Keys keys)
    {
        if (keys == Keys.None) return "";
        var parts = new List<string>();
        if (keys.HasFlag(Keys.Control)) parts.Add("CTRL");
        if (keys.HasFlag(Keys.Alt)) parts.Add("ALT");
        if (keys.HasFlag(Keys.Shift)) parts.Add("SHIFT");
        parts.Add(KeyName(keys & Keys.KeyCode).ToUpperInvariant());
        return string.Join("+", parts);
    }

    static string KeyName(Keys key) => key switch
    {
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
        >= Keys.A and <= Keys.Z => key.ToString(),
        >= Keys.F1 and <= Keys.F24 => key.ToString(),
        _ => new KeysConverter().ConvertToInvariantString(key) ?? key.ToString(),
    };
}
