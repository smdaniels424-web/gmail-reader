using System.Runtime.InteropServices;
using GmailReader.Compose;

namespace GmailReader.Tests;

/// <summary>
/// Drives the message body the way a person does: shortcut keys, typed characters and Enter delivered as
/// real Windows keyboard messages. Then checks the text, the caret and the HTML that would be sent.
/// </summary>
[Collection("Editor windows")] // open windows compete for focus, so these never run alongside each other
public class PlainTextEditorTests
{
    const int WM_KEYDOWN = 0x0100, WM_CHAR = 0x0102, VK_RETURN = 0x0D;

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    static void Type(PlainTextEditor e, string text)
    {
        foreach (var c in text)
        {
            if (c == '\n') Enter(e);
            else SendMessage(e.Handle, WM_CHAR, c, IntPtr.Zero);
        }
    }

    /// <summary>Enter goes through the editor's own key handling (lists) and then to the control.</summary>
    static void Enter(PlainTextEditor e)
    {
        var args = new KeyEventArgs(Keys.Enter);
        typeof(PlainTextEditor).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(e, new object[] { args });
        if (!args.SuppressKeyPress)
        {
            SendMessage(e.Handle, WM_KEYDOWN, VK_RETURN, IntPtr.Zero);
            SendMessage(e.Handle, WM_CHAR, '\r', IntPtr.Zero);
        }
        Application.DoEvents();
    }

    static void Press(PlainTextEditor e, Keys keys)
    {
        var msg = new Message();
        var args = new object[] { msg, keys };
        bool handled = (bool)typeof(PlainTextEditor).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(e, args)!;
        Assert.True(handled, $"{keys} wasn't handled");
    }

    /// <summary>Runs a session in a real window and returns what it produces.</summary>
    static T Session<T>(Func<PlainTextEditor, List<string>, T> work)
    {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new Form { Width = 900, Height = 600 };
                var editor = new PlainTextEditor { Dock = DockStyle.Fill };
                var said = new List<string>();
                editor.Announce += said.Add;
                form.Controls.Add(editor);
                form.Show();
                editor.Focus();
                result = work(editor, said);
            }
            catch (Exception e) { error = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new Exception("Editor session failed", error);
        return result;
    }

    static string Html(Action<PlainTextEditor> session) => Session((e, _) => { session(e); return e.Export().Html; });

    [Fact]
    public void TypedMarksBecomeHeadingsAndLists()
    {
        var html = Html(e => Type(e, "## Plan\nHello there\n- One\nTwo\n\n1. First\nSecond\n\nThanks"));
        Assert.Equal(
            "<div dir=\"ltr\"><h2>Plan</h2><div>Hello there</div><ul><li>One</li><li>Two</li></ul>" +
            "<ol><li>First</li><li>Second</li></ol><div>Thanks</div></div>", html);
    }

    [Fact]
    public void EnterContinuesTheListWithARealBulletAndEndsItOnAnEmptyItem()
    {
        var (text, said) = Session((e, said) =>
        {
            Type(e, "List:\n");
            Press(e, Keys.Control | Keys.Shift | Keys.D8);
            Type(e, "One\nTwo\n\nAfter");
            return (e.Text, said);
        });
        Assert.Equal("List:\r\n• One\r\n• Two\r\nAfter", text);
        Assert.Equal(new[] { "Bulleted list", "List ended" }, said);
    }

    /// <summary>Shift+arrow through the editor's own key handling, then to the control if it didn't take it.</summary>
    static void ShiftArrow(PlainTextEditor e, Keys arrow)
    {
        var args = new KeyEventArgs(Keys.Shift | arrow);
        typeof(PlainTextEditor).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(e, new object[] { args });
        Assert.True(args.SuppressKeyPress, $"Shift+{arrow} wasn't handled");
    }

    [Fact]
    public void ShiftDownOnTheLastLineSelectsToTheEndAndShiftUpOnTheFirstToTheStart()
    {
        var (last, first) = Session((e, _) =>
        {
            Type(e, "First line.\nLast line.");
            e.Select(e.Text.IndexOf("Last"), 0); // Home on the last line
            ShiftArrow(e, Keys.Down);
            var last = e.SelectedText;
            e.Select(e.Text.IndexOf("line."), 0);
            ShiftArrow(e, Keys.Up);
            return (last, e.SelectedText);
        });
        Assert.Equal("Last line.", last);
        Assert.Equal("First ", first);
    }

    [Fact]
    public void NumberedListCountsUp()
    {
        var text = Session((e, _) =>
        {
            Press(e, Keys.Control | Keys.Shift | Keys.D7);
            Type(e, "First\nSecond\nThird\n\nDone");
            return e.Text;
        });
        Assert.Equal("1. First\r\n2. Second\r\n3. Third\r\nDone", text);
    }

    [Fact]
    public void HeadingKeysMarkTheLineAndKeepTheCaretInItsWords()
    {
        var (text, caret, said) = Session((e, said) =>
        {
            Type(e, "Hi Jane,\nAgenda for today");
            e.Select(e.TextLength - 5, 0); // just before "today"
            Press(e, Keys.Control | Keys.Alt | Keys.D3);
            int afterHeading = e.SelectionStart;
            Press(e, Keys.Control | Keys.Alt | Keys.D1); // changing the level replaces the mark
            Press(e, Keys.Control | Keys.Alt | Keys.D0); // and normal text removes it
            Press(e, Keys.Control | Keys.Alt | Keys.D2);
            return (e.Text, afterHeading, said);
        });
        Assert.Equal("Hi Jane,\r\n## Agenda for today", text);
        Assert.Equal("Hi Jane,\r\n### Agenda for ".Length, caret);
        Assert.Equal(new[] { "Heading 3", "Heading 1", "Normal text", "Heading 2" }, said);
    }

    [Fact]
    public void BulletKeyOverSeveralLinesAndOffAgain()
    {
        var (on, off) = Session((e, _) =>
        {
            Type(e, "Milk\nEggs\nBread");
            e.SelectAll();
            Press(e, Keys.Control | Keys.Shift | Keys.D8);
            var on = e.Text;
            Press(e, Keys.Control | Keys.Shift | Keys.D8);
            return (on, e.Text);
        });
        Assert.Equal("• Milk\r\n• Eggs\r\n• Bread", on);
        Assert.Equal("Milk\r\nEggs\r\nBread", off);
    }

    [Fact]
    public void OneControlZUndoesAFormattingKey()
    {
        var text = Session((e, _) =>
        {
            Type(e, "Plan");
            Press(e, Keys.Control | Keys.Alt | Keys.D2);
            e.Undo();
            return e.Text;
        });
        Assert.Equal("Plan", text);
    }

    [Fact]
    public void ControlBackspaceDeletesTheWordBefore()
    {
        var text = Session((e, _) =>
        {
            Type(e, "Hello big world");
            Press(e, Keys.Control | Keys.Back);
            Press(e, Keys.Control | Keys.Back); // the space, then "big"
            return e.Text;
        });
        Assert.Equal("Hello ", text);
    }

    [Fact]
    public void EnterAtTheStartOfAListItemJustAddsALine()
    {
        var text = Session((e, _) =>
        {
            Type(e, "- One");
            e.Select(0, 0);
            Enter(e);
            return e.Text;
        });
        Assert.Equal("\r\n- One", text);
    }

    [Fact]
    public void FirstFocusDoesNotSelectEverything()
    {
        var length = Session((e, _) =>
        {
            var form = e.FindForm()!;
            var other = new TextBox();
            form.Controls.Add(other);
            other.Focus();
            e.Text = "Some text already there";
            e.Focus();
            return e.SelectionLength;
        });
        Assert.Equal(0, length);
    }

    [Fact]
    public void ExportEscapesHtmlKeepsBlankLinesAndNumbersFromTheFirstItem()
    {
        var (html, text) = PlainTextEditor.Export("a < b & c\n\n3. Third\n4. Fourth\n# Title\n* Star");
        Assert.Equal(
            "<div dir=\"ltr\"><div>a &lt; b &amp; c</div><div><br></div><ol start=\"3\"><li>Third</li><li>Fourth</li></ol>" +
            "<h1>Title</h1><ul><li>Star</li></ul></div>", html);
        Assert.Equal("a < b & c\n\n3. Third\n4. Fourth\nTitle\n• Star", text);
    }

    [Theory]
    [InlineData("#hashtag", PlainTextEditor.LineKind.Text)]
    [InlineData("###### Six", PlainTextEditor.LineKind.Text)]
    [InlineData("-5 degrees", PlainTextEditor.LineKind.Text)]
    [InlineData("2026 was a year", PlainTextEditor.LineKind.Text)]
    [InlineData("##### Five", PlainTextEditor.LineKind.Heading)]
    [InlineData("12) Twelve", PlainTextEditor.LineKind.Number)]
    [InlineData("• Item", PlainTextEditor.LineKind.Bullet)]
    public void OnlyRealMarksCount(string line, PlainTextEditor.LineKind kind) =>
        Assert.Equal(kind, PlainTextEditor.MarkOf(line).Kind);

    [Theory]
    [InlineData("This is **very** good", "This is <b>very</b> good")]
    [InlineData("Read _this_ and *that*.", "Read <i>this</i> and <i>that</i>.")]
    [InlineData("**_Both_**, then ***three***", "<b><i>Both</i></b>, then <b><i>three</i></b>")]
    [InlineData("5*3 and 2 * 3 and my_report_final.doc", "5*3 and 2 * 3 and my_report_final.doc")]
    [InlineData("A lone ** or * or _ stays", "A lone ** or * or _ stays")]
    [InlineData("Tom & **Jerry**", "Tom &amp; <b>Jerry</b>")]
    public void BoldAndItalicMarksOnlyCountAroundWords(string words, string html) =>
        Assert.Equal(html, PlainTextEditor.InlineHtml(words));

    [Fact]
    public void BulletStarIsNotItalic() =>
        Assert.Equal("<div dir=\"ltr\"><ul><li>Milk <i>today</i></li></ul></div>", PlainTextEditor.Export("* Milk *today*").Html);

    [Fact]
    public void ControlBAndIWrapTheWordAtTheCaretAndUnwrapIt()
    {
        var (steps, said) = Session((e, said) =>
        {
            var steps = new List<string>();
            Type(e, "Hello there friend");
            e.Select(8, 0);                           // inside "there"
            Press(e, Keys.Control | Keys.B);
            steps.Add($"{e.Text}|{e.SelectionStart}");
            Press(e, Keys.Control | Keys.I);
            steps.Add($"{e.Text}|{e.SelectionStart}");
            Press(e, Keys.Control | Keys.B);          // bold off, past the italic marks
            steps.Add($"{e.Text}|{e.SelectionStart}");
            Press(e, Keys.Control | Keys.I);          // italic off
            steps.Add($"{e.Text}|{e.SelectionStart}");
            return (steps, said);
        });
        Assert.Equal("Hello **there** friend|10", steps[0]);
        Assert.Equal("Hello **_there_** friend|11", steps[1]);
        Assert.Equal("Hello _there_ friend|9", steps[2]);
        Assert.Equal("Hello there friend|8", steps[3]);
        Assert.Equal(new[] { "Bold: there", "Italic: there", "Bold removed: there", "Italic removed: there" }, said);
    }

    [Fact]
    public void SelectedWordsAreWrappedAndUnwrappedWithOneUndoEach()
    {
        var steps = Session((e, _) =>
        {
            var steps = new List<string>();
            Type(e, "Please call me back");
            e.Select(7, 12);                          // "call me back"
            Press(e, Keys.Control | Keys.B);
            steps.Add($"{e.Text}|{e.SelectedText}");
            Press(e, Keys.Control | Keys.B);
            steps.Add($"{e.Text}|{e.SelectedText}");
            e.Undo();
            steps.Add(e.Text);
            return steps;
        });
        Assert.Equal("Please **call me back**|call me back", steps[0]);
        Assert.Equal("Please call me back|call me back", steps[1]);
        Assert.Equal("Please **call me back**", steps[2]);
    }

    /// <summary>
    /// The 2026-12-09 report: selecting from the end of a line with Shift+Down reaches into the next line, so the
    /// bold went there. The bold follows the selection; what changed is that the words are said, so it's heard.
    /// </summary>
    [Fact]
    public void SaysTheWordsThatWereMadeBold()
    {
        var (text, said) = Session((e, said) =>
        {
            Type(e, "This is supposed to be bold.\n\nThis is supposed to be Italicised.");
            e.Select(28, 38);                         // from the end of the first line to the end of the third
            Press(e, Keys.Control | Keys.B);
            return (e.Text, said);
        });
        Assert.Equal("This is supposed to be bold.\r\n\r\n**This is supposed to be Italicised.**", text);
        Assert.Equal("Bold: This is supposed to be Italicised.", said.Single());
    }

    [Fact]
    public void ASelectionOfOnlyLineBreaksChangesNothing()
    {
        var (text, said) = Session((e, said) =>
        {
            Type(e, "First line.\n\n\nNext line.");
            e.Select(11, 6);                          // the three line breaks
            Press(e, Keys.Control | Keys.I);
            return (e.Text, said);
        });
        Assert.Equal("First line.\r\n\r\n\r\nNext line.", text);
        Assert.Equal("No words selected, so nothing was made italic", said.Single());
    }

    [Fact]
    public void WithNoWordTheMarksAreTypedReadyToFill()
    {
        var text = Session((e, _) =>
        {
            Type(e, "Note: ");
            Press(e, Keys.Control | Keys.B);
            Type(e, "urgent");
            return e.Text;
        });
        Assert.Equal("Note: **urgent**", text);
    }

    /// <summary>The 2026-12-10 report: Control+B, type, Control+B again took the marks away instead of ending the bold.</summary>
    [Fact]
    public void SecondControlBEndsTheBoldAndTypingGoesOnPlain()
    {
        var (text, said) = Session((e, said) =>
        {
            Type(e, "Make this ");
            Press(e, Keys.Control | Keys.B);
            Type(e, "very bold");
            Press(e, Keys.Control | Keys.B);
            Type(e, " and then ");
            Press(e, Keys.Control | Keys.I);
            Type(e, "slanted");
            Press(e, Keys.Control | Keys.I);
            Type(e, ".");
            return (e.Text, said);
        });
        Assert.Equal("Make this **very bold** and then _slanted_.", text);
        Assert.Equal(new[] { "Bold, type the words", "Bold off", "Italic, type the words", "Italic off" }, said);
    }

    [Fact]
    public void EndingBoldInsideBoldItalicStepsPastBothMarks()
    {
        var text = Session((e, _) =>
        {
            Press(e, Keys.Control | Keys.B);
            Press(e, Keys.Control | Keys.I);
            Type(e, "Both");
            Press(e, Keys.Control | Keys.I);          // italic ends, still bold
            Type(e, " bold");
            Press(e, Keys.Control | Keys.B);
            Type(e, " plain");
            return e.Text;
        });
        Assert.Equal("**_Both_ bold** plain", text);
    }

    [Fact]
    public void ControlBTwiceWithNothingTypedTakesTheEmptyMarksAway()
    {
        var (text, said) = Session((e, said) =>
        {
            Type(e, "Hi ");
            Press(e, Keys.Control | Keys.B);
            Press(e, Keys.Control | Keys.B);
            return (e.Text, said);
        });
        Assert.Equal("Hi ", text);
        Assert.Equal("Bold removed", said.Last());
    }
}
