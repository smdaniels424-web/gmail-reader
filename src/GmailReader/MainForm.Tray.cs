using System.Runtime.InteropServices;

namespace GmailReader;

/// <summary>
/// Running with the window closed, as in Claude Code Reader and Text Reader (the user's request, 2026-12-26): Alt+F4 only
/// hides the window, and new mail is still checked for, silently. The desktop shortcut's key or the icon in the system tray brings
/// it back, on the inbox. Quitting is in the lists' Shift+F10 menu and the tray icon's menu, with no hot key.
/// </summary>
public sealed partial class MainForm
{
    /// <summary>Null with sample data, where Alt+F4 really closes.</summary>
    NotifyIcon? tray;
    readonly ContextMenuStrip? windowMenu;
    bool quitting;
    DateTime hidAt;

    void SetUpTray()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };
        menu.Items.Add("Open Gmail Reader", null, (_, _) => BeginInvoke(BringToFront));
        menu.Items.Add("Quit Gmail Reader", null, (_, _) => BeginInvoke(Quit));
        tray = new NotifyIcon
        {
            Text = "Gmail Reader",
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true,
        };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) BringToFront(); };
        tray.DoubleClick += (_, _) => BringToFront();
    }

    /// <summary>Shift+F10 or the Applications key in a list. Each line has its key in the text, so braille shows both.</summary>
    ContextMenuStrip? CreateWindowMenu()
    {
        if (sampleMode) return null;
        var menu = new ContextMenuStrip { ShowImageMargin = false };
        menu.Items.Add("Hide the window, still running, Alt+F4", null, (_, _) => BeginInvoke(Close));
        menu.Items.Add("Quit Gmail Reader", null, (_, _) => BeginInvoke(Quit));
        menu.Opened += (_, _) => menu.Items[0].Select();
        return menu;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Windows shutting down, or another program ending this one, really closes it.
        if (e.CloseReason == CloseReason.UserClosing && !quitting && tray is not null)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        tray?.Dispose(); // or the icon stays in the tray until the mouse passes over it
        base.OnFormClosed(e);
    }

    void HideToTray()
    {
        // Back to the inbox: a reply arriving in a conversation left open would be marked read with nobody there.
        if (!IsShowingInboxList) ShowInbox(current);
        // The window started by the shortcut holds its hot key, and Windows would then activate the hidden window itself
        // rather than run the shortcut. Without it, the key starts a second copy, which has this one come forward.
        SendMessage(Handle, WM_SETHOTKEY, IntPtr.Zero, IntPtr.Zero);
        Visible = false;
        hidAt = DateTime.Now;
        var key = AppSettings.Current.OpenAppHotkey;
        Say(key == Keys.None ? "Still running, in the system tray." : $"Still running. {AppHotkey.Describe(key)} opens it.");
    }

    bool IsShowingInboxList => !atHome && openThread is null && search is null;

    void Quit()
    {
        // A message being written, or another window, is open on top: show it, so nothing in it is lost.
        if (OwnedForms.Any(f => f.Visible)) { BringToFront(); return; }
        quitting = true;
        Close();
    }

    /// <summary>
    /// Says it through NVDA. Just after the window hides, it waits for focus to settle in the next program, whose focus
    /// would replace the braille message straight away.
    /// </summary>
    async void Say(string text)
    {
        if (hidAt.AddSeconds(1) - DateTime.Now is { Ticks: > 0 } wait) await Task.Delay(wait);
        if (!IsDisposed) Say(ActiveList, text);
    }

    const int WM_SETHOTKEY = 0x32;
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}