namespace GmailReader;

/// <summary>
/// A read-only box that shows a key combination and changes it to whatever you press.
/// Tab, Shift+Tab, Escape and Enter still work as usual, so you can always leave it.
/// The app's own hotkey is switched off while you're in the box, so pressing it shows it rather than firing it.
/// </summary>
public sealed class HotkeyBox : TextBox
{
    Keys keys;

    public HotkeyBox()
    {
        ReadOnly = true;
        BackColor = SystemColors.Window;
        ShortcutsEnabled = false;
    }

    public Keys Keys
    {
        get => keys;
        set { keys = value; Text = AppHotkey.Describe(value); }
    }

    /// <summary>Raised when a valid new key is pressed.</summary>
    public event Action? KeysChanged;
    /// <summary>Raised with a hint when the pressed keys can't be used.</summary>
    public event Action<string>? Rejected;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Tab or (Keys.Shift | Keys.Tab) or Keys.Escape or Keys.Enter)
            return base.ProcessCmdKey(ref msg, keyData);
        var key = keyData & Keys.KeyCode;
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu) return true; // still holding modifiers
        if (!AppHotkey.IsValid(keyData))
        {
            // Plain arrows and letters are let through so NVDA can still review the text.
            if ((keyData & (Keys.Control | Keys.Alt)) == 0) return base.ProcessCmdKey(ref msg, keyData);
            Rejected?.Invoke("Use Control or Alt with a letter, number or function key.");
            return true;
        }
        if (keyData != keys)
        {
            Keys = keyData;
            KeysChanged?.Invoke();
        }
        return true;
    }

    protected override void OnEnter(EventArgs e)
    {
        AppHotkey.Unregister();
        base.OnEnter(e);
    }

    protected override void OnLeave(EventArgs e)
    {
        base.OnLeave(e);
        AppHotkey.Register(AppSettings.Current.OpenAppHotkey);
    }
}
