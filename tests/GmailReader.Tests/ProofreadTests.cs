using System.Text.Json.Nodes;
using GmailReader.Compose;
using GmailReader.Proofread;

namespace GmailReader.Tests;

public class ProofreadTests
{
    [Theory]
    [InlineData("This si a test of my tool.", "This is a test of my tool.")]
    [InlineData("I am going t otry to deliverarely make ypos .so it can fix them.", "I am going to try to deliberately make typos so it can fix them.")]
    [InlineData("Hi Sam,\n\ni dont know.\n\nThanks", "Hi Sam,\n\nI don't know.\n\nThanks")]
    [InlineData("No changes here.", "No changes here.")]
    [InlineData("", "")]
    [InlineData("the the end", "the end")]
    public void ChangesRebuildTheCorrectedText(string original, string corrected)
    {
        var changes = TextDiff.Changes(original, corrected);
        Assert.Equal(corrected, TextDiff.Apply(original, changes));
        if (original == corrected) Assert.Empty(changes);
    }

    [Fact]
    public void ChangesTouchOnlyTheMistakenWords()
    {
        var changes = TextDiff.Changes("My dog is verysweet today and teh cat too.", "My dog is very sweet today and the cat too.");
        Assert.Equal(2, changes.Count);
        Assert.Equal(new TextChange(10, 9, "very sweet"), changes[0]);
        Assert.Equal(new TextChange(30, 3, "the"), changes[1]);
    }

    [Fact]
    public void ReadsStructuredAndPlainTextAnswers()
    {
        var structured = ProofreadPrompt.ParseAnswer(JsonNode.Parse("""{"subject":"Lunch","body":"See you."}"""));
        Assert.Equal(("Lunch", "See you."), structured!.Value);

        var plain = ProofreadPrompt.ParseAnswer(JsonValue.Create("""Here you go: {"body":"Fixed."}"""));
        Assert.Equal((null, "Fixed."), plain!.Value);

        Assert.Null(ProofreadPrompt.ParseAnswer(JsonValue.Create("no json")));
    }

    [Fact]
    public void ReportsWhenClaudeCodeIsNotSignedIn()
    {
        var e = Assert.Throws<ProofreadException>(() => ClaudeCode.ReadResult(
            """{"type":"result","is_error":true,"result":"Not logged in · Please run /login"}""", ""));
        Assert.Contains("isn't signed in", e.Message);
    }

    [Fact]
    public void ReadsClaudeCodeStructuredOutput()
    {
        var answer = ClaudeCode.ReadResult("""{"type":"result","is_error":false,"result":"","structured_output":{"body":"Hi."}}""", "");
        Assert.Equal("Hi.", (string?)answer!["body"]);
    }
}

[Collection("Editor windows")]
public class ProofreadEditorTests
{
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

    [Fact]
    public void AppliesFixesKeepsMarksAndCaretAndUndoesInOneStep()
    {
        var (fixedText, html, caretWord, undone) = RunSta(() =>
        {
            using var form = new Form();
            var editor = new PlainTextEditor();
            form.Controls.Add(editor);
            form.CreateControl();
            _ = editor.Handle;
            editor.Text = "## Hi teh team\r\n• This si a list\r\nThe end is verysweet. Thanks";
            editor.Select(editor.Text.IndexOf("Thanks"), 0);
            editor.ClearUndo();

            const string corrected = "## Hi the team\n• This is a list\nThe end is very sweet. Thanks";
            editor.ApplyChanges(TextDiff.Changes(editor.BodyText, corrected));
            var result = (editor.BodyText, editor.Export().Html, editor.Text[editor.SelectionStart..]);
            editor.Undo();
            return (result.BodyText, result.Item2, result.Item3, editor.BodyText);
        });

        Assert.Equal("## Hi the team\n• This is a list\nThe end is very sweet. Thanks", fixedText);
        Assert.Contains("<h2>Hi the team</h2><ul><li>This is a list</li></ul>", html);
        Assert.Equal("Thanks", caretWord);
        Assert.Equal("## Hi teh team\n• This si a list\nThe end is verysweet. Thanks", undone);
    }

    /// <summary>
    /// Calls the real Claude through Claude Code. Opt-in, because it needs a signed-in Claude Code:
    /// set GMAILREADER_LIVE_PROOFREAD=1 to run it.
    /// </summary>
    [Fact]
    public async Task LiveProofreadFixesASloppyEmail()
    {
        if (Environment.GetEnvironmentVariable("GMAILREADER_LIVE_PROOFREAD") != "1") return;
        const string body = "Hi Jen,\n\ni wanted to see if your free for lunch on friday. Theres a new taco place by the libary thats supposed to be relly good lol.\n\nMy dog is being verysweet today btw, she says hi.\nSarah";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var answer = await ClaudeCode.AskAsync(ProofreadPrompt.System, ProofreadPrompt.BuildRequest("lunch on fridya", body),
            ProofreadPrompt.Schema(true), CancellationToken.None);
        var (subject, fixedBody) = ProofreadPrompt.ParseAnswer(answer)!.Value;
        Console.WriteLine($"{watch.Elapsed.TotalSeconds:0.0} s\n{subject}\n{fixedBody}");

        Assert.Equal("Lunch on Friday", subject);
        Assert.Contains("I wanted to see if you're free for lunch on Friday.", fixedBody);
        Assert.Contains("library", fixedBody);
        Assert.Contains("really good lol", fixedBody);
        Assert.Contains("very sweet today btw", fixedBody);
        Assert.Equal(body.Count(c => c == '\n'), fixedBody.Count(c => c == '\n'));
        Assert.Equal(fixedBody, TextDiff.Apply(body, TextDiff.Changes(body, fixedBody)));
    }
}
