using System.Runtime.InteropServices;

namespace GmailReader;

/// <summary>
/// The system-wide key that brings Gmail Reader to the front from any program.
/// While the app runs it's a registered Windows hotkey; when the app isn't running,
/// the same key on the desktop shortcut starts it (see <see cref="DesktopShortcut"/>).
/// </summary>
public static class AppHotkey
{
    public const Keys Default = Keys.Control | Keys.Alt | Keys.Shift | Keys.G;

    const int Id = 1;
    const int MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
    public const int WM_HOTKEY = 0x0312;

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr hWnd, int id, int modifiers, int vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    static IntPtr window;
    static bool registered;

    /// <summary>
    /// Registers <paramref name="keys"/> for <paramref name="handle"/>, replacing any earlier key.
    /// Keys.None turns the hotkey off. Returns false if another program already uses the key.
    /// </summary>
    public static bool Register(IntPtr handle, Keys keys)
    {
        Unregister();
        window = handle;
        if (keys == Keys.None || window == IntPtr.Zero) return true;
        int modifiers = MOD_NOREPEAT
            | (keys.HasFlag(Keys.Control) ? MOD_CONTROL : 0)
            | (keys.HasFlag(Keys.Alt) ? MOD_ALT : 0)
            | (keys.HasFlag(Keys.Shift) ? MOD_SHIFT : 0);
        registered = RegisterHotKey(window, Id, modifiers, (int)(keys & Keys.KeyCode));
        return registered;
    }

    /// <summary>Registers a new key for the window that registered last.</summary>
    public static bool Register(Keys keys) => Register(window, keys);

    public static void Unregister()
    {
        if (registered) UnregisterHotKey(window, Id);
        registered = false;
    }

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
