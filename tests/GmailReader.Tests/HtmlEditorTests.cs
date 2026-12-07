using System.Text.Json;
using GmailReader.Compose;

namespace GmailReader.Tests;

/// <summary>
/// Drives the body editor the way a person does: shortcut keys and Enter go in as real key presses
/// through Edge, typed text as text input. Then checks the email that would be sent and what was announced.
/// </summary>
[Collection("Editor windows")] // open windows compete for focus, so these never run alongside each other
public class HtmlEditorTests
{
    const int Alt = 1, Ctrl = 2, Shift = 8;

    sealed class Session
    {
        public required HtmlEditor Editor { get; init; }
        public required TextBox After { get; init; }
        public List<string> Said { get; } = new();

        static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

        Task Send(string method, object args) =>
            Editor.CoreWebView2.CallDevToolsProtocolMethodAsync(method, JsonSerializer.Serialize(args, Json));

        public async Task Type(string text)
        {
            foreach (var part in text.Split('\n').Select((t, i) => (t, i)))
            {
                if (part.i > 0) await Enter();
                if (part.t.Length > 0) await Send("Input.insertText", new { text = part.t });
            }
            await Settle();
        }

        public async Task Key(string key, string code, int vk, int modifiers = 0, string? text = null)
        {
            await Send("Input.dispatchKeyEvent", new { type = text is null ? "rawKeyDown" : "keyDown", key, code, windowsVirtualKeyCode = vk, modifiers, text });
            await Send("Input.dispatchKeyEvent", new { type = "keyUp", key, code, windowsVirtualKeyCode = vk, modifiers });
            await Settle();
        }

        public Task Enter() => Key("Enter", "Enter", 13, text: "\r");
        public Task Heading(int level) => Key(level.ToString(), $"Digit{level}", '0' + level, Ctrl | Alt);
        public Task Bullets() => Key("*", "Digit8", '8', Ctrl | Shift);
        public Task Numbers() => Key("&", "Digit7", '7', Ctrl | Shift);
        public Task Bold() => Key("b", "KeyB", 'B', Ctrl);

        /// <summary>Lets queued page work and posted messages arrive.</summary>
        public static async Task Settle()
        {
            for (int i = 0; i < 5; i++) { await Task.Delay(20); Application.DoEvents(); }
        }
    }

    static T Run<T>(Func<Session, Task<T>> work)
    {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            HtmlEditor.DataFolder = Path.Combine(Path.GetTempPath(), "GmailReaderTests", "WebView2");
            using var form = new Form { Size = new Size(800, 500) };
            var editor = new HtmlEditor { Dock = DockStyle.Fill };
            var after = new TextBox { Dock = DockStyle.Bottom, AccessibleName = "After" };
            form.Controls.Add(editor);
            form.Controls.Add(after);
            form.ActiveControl = editor;
            var session = new Session { Editor = editor, After = after };
            editor.Announce += session.Said.Add;
            form.Shown += async (_, _) =>
            {
                try
                {
                    var timeout = Task.Delay(TimeSpan.FromSeconds(30));
                    if (await Task.WhenAny(editor.Ready, timeout) == timeout) throw new TimeoutException("Editor didn't start");
                    await editor.Ready;
                    editor.FocusEditor();
                    await Session.Settle();
                    result = await work(session);
                }
                catch (Exception e) { error = e; }
                finally { form.Close(); }
            };
            Application.Run(form);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new Exception("Editor session failed", error);
        return result;
    }

    static string Html(Func<Session, Task> typing) => Run(async s => { await typing(s); return (await s.Editor.ExportAsync()).Html; });

    [Fact]
    public void HeadingTypedOnEmptyLineThenNormalText()
    {
        var html = Html(async e =>
        {
            await e.Heading(1);
            await e.Type("Plan\nDetails here");
        });
        Assert.Equal("<div dir=\"ltr\"><h1>Plan</h1><div>Details here</div></div>", html);
    }

    [Fact]
    public void BulletsTypedThenEndedWithEmptyEnter()
    {
        var html = Html(async e =>
        {
            await e.Type("List:\n");
            await e.Bullets();
            await e.Type("One\nTwo\n\nAfter");
        });
        Assert.Equal("<div dir=\"ltr\"><div>List:</div><ul><li>One</li><li>Two</li></ul><div>After</div></div>", html);
    }

    [Fact]
    public void NumberedListAndBoldWhileTyping()
    {
        var html = Html(async e =>
        {
            await e.Numbers();
            await e.Type("First\nSecond\n\n");
            await e.Bold();
            await e.Type("Bold");
            await e.Bold();
            await e.Type(" plain");
        });
        Assert.Equal("<div dir=\"ltr\"><ol><li>First</li><li>Second</li></ol><div><b>Bold</b> plain</div></div>", html);
    }

    [Fact]
    public void EnterInTheMiddleOfAHeadingSplitsItAndTheRestIsNormal()
    {
        var html = Html(async e =>
        {
            await e.Heading(3);
            await e.Type("Test heading");
            await e.Key("Home", "Home", 0x24);
            for (int i = 0; i < 5; i++) await e.Key("ArrowRight", "ArrowRight", 0x27);
            await e.Enter();
            await e.Type("This is a bulleted list:");
        });
        Assert.Equal("<div dir=\"ltr\"><h3>Test </h3><div>This is a bulleted list:heading</div></div>", html);
    }

    [Fact]
    public void HeadingInTheMiddleOfAReply()
    {
        var html = Html(async e =>
        {
            await e.Type("Hi Jane,\n");
            await e.Heading(3);
            await e.Type("Agenda\n");
            await e.Bullets();
            await e.Type("Budget\n\nThanks");
        });
        Assert.Equal("<div dir=\"ltr\"><div>Hi Jane,</div><h3>Agenda</h3><ul><li>Budget</li></ul><div>Thanks</div></div>", html);
    }

    [Fact]
    public void AllFiveHeadingLevelsAndBackToNormal()
    {
        var html = Html(async e =>
        {
            for (int level = 1; level <= 5; level++)
            {
                await e.Heading(level);
                await e.Type($"H{level}\n");
            }
            await e.Heading(2);
            await e.Heading(0);
            await e.Type("Plain");
        });
        Assert.Equal("<div dir=\"ltr\"><h1>H1</h1><h2>H2</h2><h3>H3</h3><h4>H4</h4><h5>H5</h5><div>Plain</div></div>", html);
    }

    [Fact]
    public void PlainTextVersionShowsBulletsAndNumbers()
    {
        var text = Run(async e =>
        {
            await e.Heading(2);
            await e.Type("Plan\nHello\n");
            await e.Bullets();
            await e.Type("One\nTwo\n\n");
            await e.Numbers();
            await e.Type("First");
            return (await e.Editor.ExportAsync()).Text;
        });
        Assert.Equal("Plan\nHello\n• One\n• Two\n1. First", text);
    }

    [Fact]
    public void EscapesHtmlAndKeepsBlankLines()
    {
        var html = Html(e => e.Type("a < b & c\n\nend"));
        Assert.Equal("<div dir=\"ltr\"><div>a &lt; b &amp; c</div><div><br></div><div>end</div></div>", html);
    }

    [Fact]
    public void AnnouncesEachChange()
    {
        var said = Run(async e =>
        {
            await e.Heading(2);
            await e.Type("Title\n");
            await e.Bullets();
            await e.Type("One\n\n");
            await e.Bold();
            await e.Bold();
            return e.Said;
        });
        Assert.Equal(new[] { "Heading 2", "Normal text", "Bulleted list", "List ended", "Bold on", "Bold off" }, said);
    }

    [Fact]
    public void ComposeKeysInTheBodyReachTheWindow()
    {
        var commands = Run(async e =>
        {
            var seen = new List<string>();
            e.Editor.Command += seen.Add;
            await e.Key("Enter", "Enter", 13, Ctrl);
            await e.Key("A", "KeyA", 'A', Ctrl | Shift);
            await e.Key("B", "KeyB", 'B', Ctrl | Shift);
            await e.Key("Escape", "Escape", 0x1B);
            return seen;
        });
        Assert.Equal(new[] { "send", "attach", "bcc", "escape" }, commands);
    }

    /// <summary>
    /// NVDA only uses browse mode for read-only web pages. The whole page must be the editor,
    /// so NVDA stays in focus mode and doesn't put an "edt" field around the text.
    /// </summary>
    [Fact]
    public void WholePageIsEditableSoNvdaStaysInFocusMode()
    {
        var root = Run(async e =>
        {
            await e.Type("Hello");
            var json = await e.Editor.CoreWebView2.CallDevToolsProtocolMethodAsync("Accessibility.getFullAXTree", "{}");
            using var doc = JsonDocument.Parse(json);
            var node = doc.RootElement.GetProperty("nodes").EnumerateArray()
                .First(n => n.GetProperty("role").GetProperty("value").GetString() == "RootWebArea");
            return node.GetProperty("properties").EnumerateArray()
                .ToDictionary(p => p.GetProperty("name").GetString()!, p => p.GetProperty("value").GetProperty("value").ToString());
        });
        Assert.Equal("richtext", root["editable"]);
        Assert.False(root.TryGetValue("readonly", out var readOnly) && readOnly == "True");
        Assert.DoesNotContain(root.Keys, k => k == "readonly" && root[k] == "true");
    }

    [Fact]
    public void TabLeavesTheBodyForTheNextField()
    {
        var focused = Run(async e =>
        {
            await e.Type("Hello");
            await e.Key("Tab", "Tab", 9);
            await Session.Settle();
            bool movedOn = e.After.Focused;
            var typed = (await e.Editor.ExportAsync()).Text;
            return movedOn && typed == "Hello";
        });
        Assert.True(focused);
    }

    [Fact]
    public void BodyHasKeyboardFocusAndTracksLength()
    {
        var (focused, length) = Run(async e =>
        {
            var focus = await e.Editor.RunScriptAsync("document.hasFocus() && document.activeElement === ed");
            await e.Type("Hello");
            return (focus, e.Editor.TextLength);
        });
        Assert.Equal("true", focused);
        Assert.Equal(5, length);
    }
}
