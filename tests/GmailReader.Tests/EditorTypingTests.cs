using System.Runtime.InteropServices;
using GmailReader.Compose;

namespace GmailReader.Tests;

/// <summary>
/// Drives the editor the way a person does: shortcut first, then typed characters and Enter
/// delivered as real Windows keyboard messages, then checks the HTML that would be sent.
/// </summary>
[Collection("Editor windows")] // open windows compete for focus, so these never run alongside each other
public class EditorTypingTests
{
    const int WM_KEYDOWN = 0x0100, WM_CHAR = 0x0102, VK_RETURN = 0x0D;

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    static void Type(RichTextEditor e, string text)
    {
        foreach (var c in text)
        {
            if (c == '\n') Enter(e);
            else SendMessage(e.Handle, WM_CHAR, c, IntPtr.Zero);
        }
    }

    /// <summary>Enter goes through the editor's own key handling (lists and headings) and then to the control.</summary>
    static void Enter(RichTextEditor e)
    {
        var args = new KeyEventArgs(Keys.Enter);
        typeof(RichTextEditor).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(e, new object[] { args });
        Application.DoEvents(); // run anything the editor queued with BeginInvoke
        if (!args.SuppressKeyPress)
        {
            SendMessage(e.Handle, WM_KEYDOWN, VK_RETURN, IntPtr.Zero);
            SendMessage(e.Handle, WM_CHAR, '\r', IntPtr.Zero);
        }
        Application.DoEvents();
    }

    static string Html(Action<RichTextEditor> session)
    {
        string result = "";
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new Form { Font = new Font("Segoe UI", 11f) };
                var editor = new RichTextEditor { Dock = DockStyle.Fill };
                form.Controls.Add(editor);
                form.Show();
                editor.Focus();
                session(editor);
                Application.DoEvents();
                result = editor.Export().Html;
            }
            catch (Exception e) { error = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new Exception("Editor session failed", error);
        return result;
    }

    [Fact]
    public void HeadingTypedOnEmptyLineThenNormalText()
    {
        var html = Html(e =>
        {
            e.SetHeading(1);
            Type(e, "Plan\nDetails here");
        });
        Assert.Equal("<div dir=\"ltr\"><h1>Plan</h1><div>Details here</div></div>", html);
    }

    [Fact]
    public void BulletsTypedThenEndedWithEmptyEnter()
    {
        var html = Html(e =>
        {
            Type(e, "List:\n");
            e.ToggleBullets();
            Type(e, "One\nTwo\n\nAfter");
        });
        Assert.Equal("<div dir=\"ltr\"><div>List:</div><ul><li>One</li><li>Two</li></ul><div>After</div></div>", html);
    }

    [Fact]
    public void NumberedListAndBoldWhileTyping()
    {
        var html = Html(e =>
        {
            e.ToggleNumbers();
            Type(e, "First\nSecond\n\n");
            e.ToggleBold();
            Type(e, "Bold");
            e.ToggleBold();
            Type(e, " plain");
        });
        Assert.Equal("<div dir=\"ltr\"><ol><li>First</li><li>Second</li></ol><div><b>Bold</b> plain</div></div>", html);
    }

    [Fact]
    public void EnterInTheMiddleOfAHeadingSplitsItAndTheRestIsNormal()
    {
        var html = Html(e =>
        {
            e.SetHeading(3);
            Type(e, "Test heading");
            Enter(e);
            Type(e, "This is a bulleted list:");
        });
        Assert.Equal("<div dir=\"ltr\"><h3>Test heading</h3><div>This is a bulleted list:</div></div>", html);
    }

    [Fact]
    public void HeadingInTheMiddleOfAReply()
    {
        var html = Html(e =>
        {
            Type(e, "Hi Jane,\n");
            e.SetHeading(3);
            Type(e, "Agenda\n");
            e.ToggleBullets();
            Type(e, "Budget\n\nThanks");
        });
        Assert.Equal("<div dir=\"ltr\"><div>Hi Jane,</div><h3>Agenda</h3><ul><li>Budget</li></ul><div>Thanks</div></div>", html);
    }
}
