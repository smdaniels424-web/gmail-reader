using GmailReader.Compose;

namespace GmailReader.Tests;

[Collection("Editor windows")]
public class RichTextEditorTests
{
    /// <summary>Windows Forms controls need a single-threaded apartment thread.</summary>
    static T RunSta<T>(Func<T> work)
    {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { result = work(); }
            catch (Exception e) { error = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw new Exception("STA work failed", error);
        return result;
    }

    static (string Html, string Text) Build(Action<RichTextEditor> edit) => RunSta(() =>
    {
        using var form = new Form();
        var editor = new RichTextEditor();
        form.Controls.Add(editor);
        form.CreateControl();
        _ = editor.Handle;
        edit(editor);
        return editor.Export();
    });

    static void Place(RichTextEditor e, int start, int length = 0) => e.Select(start, length);

    [Fact]
    public void ExportsHeadingsBoldItalicAndLists()
    {
        var (html, text) = Build(e =>
        {
            e.Text = "Plan\nHello big world\nOne\nTwo\nFirst";
            Place(e, 0); e.SetHeading(2);
            Place(e, 11, 3); e.ToggleBold();      // "big"
            Place(e, 15, 5); e.ToggleItalic();    // "world"
            Place(e, 21, 7); e.ToggleBullets();   // "One" and "Two"
            Place(e, 29); e.ToggleNumbers();      // "First"
        });

        Assert.Equal(
            "<div dir=\"ltr\"><h2>Plan</h2><div>Hello <b>big</b> <i>world</i></div>" +
            "<ul><li>One</li><li>Two</li></ul><ol><li>First</li></ol></div>", html);
        Assert.Equal("Plan\nHello big world\n• One\n• Two\n1. First", text);
    }

    [Fact]
    public void AllFiveHeadingLevelsAndNormalText()
    {
        var (html, _) = Build(e =>
        {
            e.Text = "A\nB\nC\nD\nE\nF";
            for (int level = 1; level <= 5; level++)
            {
                Place(e, (level - 1) * 2);
                e.SetHeading(level);
            }
            Place(e, 0); e.SetHeading(0); // back to normal
        });
        Assert.Equal("<div dir=\"ltr\"><div>A</div><h2>B</h2><h3>C</h3><h4>D</h4><h5>E</h5><div>F</div></div>", html);
    }

    [Fact]
    public void EscapesHtmlAndKeepsBlankLines()
    {
        var (html, _) = Build(e => e.Text = "a < b & c\n\nend");
        Assert.Equal("<div dir=\"ltr\"><div>a &lt; b &amp; c</div><div><br></div><div>end</div></div>", html);
    }
}
