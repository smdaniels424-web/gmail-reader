using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace GmailReader.Compose;

/// <summary>
/// The message body: a plain Windows text box, the kind classic Notepad uses. NVDA places the caret in it by
/// simple character counts, so braille cursor routing lands where it's pressed. (In a rich edit box NVDA has to
/// search for the spot, and in testing with the Q40 routing there mostly did nothing.)
/// Formatting is typed as visible marks at the start of a line, so it shows in braille while writing:
/// "• ", "- " or "* " for a bullet, "1. " for a numbered item, "# " to "##### " for heading 1 to 5.
/// Bold and italic are marks around words: **bold**, and _italic_ or *italic*.
/// They become real headings, lists, bold and italic when the email is sent.
/// </summary>
public sealed partial class PlainTextEditor : TextBox
{
    public const string Bullet = "• ";

    public PlainTextEditor()
    {
        Multiline = true;
        AcceptsReturn = true;
        AcceptsTab = false;
        WordWrap = true;
        ScrollBars = ScrollBars.Vertical;
        MaxLength = int.MaxValue;
        Font = new Font("Segoe UI", 11f);
        // A text box that has never had a caret position selects all its text when it first gets focus.
        Select(0, 0);
    }

    /// <summary>Setting the text also forgets the caret position, so it's given one again (see the constructor).</summary>
    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => base.Text;
        set { base.Text = value; Select(0, 0); }
    }

    /// <summary>Raised with short status text ("Bulleted list", "Heading 2") for the screen reader.</summary>
    public event Action<string>? Announce;

    /// <summary>The text with "\n" line breaks, the form proofreading and export work with.</summary>
    public string BodyText => Text.Replace("\r\n", "\n");

    // ---- Line marks ----

    public enum LineKind { Text, Heading, Bullet, Number }

    /// <summary>What a line's mark says it is. Length is the mark with its space; Level is the heading level or the number.</summary>
    public readonly record struct LineMark(LineKind Kind, int Level, int Length, char Symbol);

    [GeneratedRegex(@"^(?:(?<h>#{1,5}) |(?<b>[•*-]) |(?<n>\d{1,3})(?<d>[.)]) )")]
    private static partial Regex MarkPattern();

    public static LineMark MarkOf(string line)
    {
        var m = MarkPattern().Match(line);
        if (!m.Success) return new LineMark(LineKind.Text, 0, 0, ' ');
        if (m.Groups["h"].Success) return new LineMark(LineKind.Heading, m.Groups["h"].Length, m.Length, '#');
        if (m.Groups["b"].Success) return new LineMark(LineKind.Bullet, 0, m.Length, m.Groups["b"].Value[0]);
        return new LineMark(LineKind.Number, int.Parse(m.Groups["n"].Value), m.Length, m.Groups["d"].Value[0]);
    }

    /// <summary>Start and end (before the line break) of the line holding position pos, in Text.</summary>
    (int Start, int End) LineAt(int pos)
    {
        var text = Text;
        pos = Math.Clamp(pos, 0, text.Length);
        int start = pos == 0 ? 0 : text.LastIndexOf('\n', pos - 1) + 1;
        int end = text.IndexOfAny(['\r', '\n'], start);
        return (start, end < 0 ? text.Length : end);
    }

    string LineText((int Start, int End) line) => Text[line.Start..line.End];

    /// <summary>The mark of the line just above the given line start, or plain text when there isn't one.</summary>
    LineMark MarkAbove(int lineStart) => lineStart == 0 ? MarkOf("") : MarkOf(LineText(LineAt(lineStart - 1)));

    /// <summary>
    /// Gives every line the selection touches a new mark (null removes it). One Control+Z undoes it.
    /// With no selection the caret stays in the same spot in the line's words.
    /// </summary>
    void Remark(Func<int, string?> markForLine)
    {
        int selStart = SelectionStart, selEnd = selStart + SelectionLength;
        var first = LineAt(selStart);
        var last = SelectionLength > 0 ? LineAt(selEnd - 1) : first;
        if (last.End < first.Start) last = first;

        var lines = Text[first.Start..last.End].Split("\r\n");
        int caretInWords = Math.Max(0, selStart - first.Start - MarkOf(lines[0]).Length);
        int firstNewMark = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            var words = lines[i][MarkOf(lines[i]).Length..];
            var mark = markForLine(i) ?? "";
            if (i == 0) firstNewMark = mark.Length;
            lines[i] = mark + words;
        }
        var replacement = string.Join("\r\n", lines);

        Select(first.Start, last.End - first.Start);
        Paste(replacement); // Paste, unlike setting Text, keeps Control+Z working
        if (selEnd > selStart) Select(first.Start, replacement.Length);
        else Select(first.Start + Math.Min(firstNewMark + caretInWords, lines[0].Length), 0);
    }

    // ---- Commands ----

    public void SetHeading(int level)
    {
        Remark(_ => level == 0 ? null : new string('#', level) + " ");
        Announce?.Invoke(level == 0 ? "Normal text" : $"Heading {level}");
    }

    public void ToggleBullets()
    {
        bool on = MarkOf(LineText(LineAt(SelectionStart))).Kind != LineKind.Bullet;
        Remark(_ => on ? Bullet : null);
        Announce?.Invoke(on ? "Bulleted list" : "List off");
    }

    public void ToggleNumbers()
    {
        var line = LineAt(SelectionStart);
        bool on = MarkOf(LineText(line)).Kind != LineKind.Number;
        var above = MarkAbove(line.Start);
        int first = above.Kind == LineKind.Number ? above.Level + 1 : 1;
        char dot = above.Kind == LineKind.Number ? above.Symbol : '.';
        Remark(i => on ? $"{first + i}{dot} " : null);
        Announce?.Invoke(on ? "Numbered list" : "List off");
    }

    // ---- Bold and italic ----

    public const string BoldMark = "**", ItalicMark = "_";

    public void ToggleBold() => ToggleInline(BoldMark, "Bold");
    public void ToggleItalic() => ToggleInline(ItalicMark, "Italic");

    /// <summary>
    /// Wraps the selection, or the word at the caret, in <paramref name="mark"/>, or unwraps it if it's already
    /// wrapped. With no word at the caret it types a pair of marks and puts the caret between them, ready to type.
    /// Done with Paste, so one Control+Z undoes it.
    /// </summary>
    void ToggleInline(string mark, string name)
    {
        var text = Text;
        if (SelectionLength == 0 && StepPastClosingMark(text, mark))
        {
            Announce?.Invoke($"{name} off");
            return;
        }
        int start = SelectionStart, end = start + SelectionLength;
        if (SelectionLength > 0)
        {
            while (start < end && char.IsWhiteSpace(text[start])) start++;
            while (end > start && char.IsWhiteSpace(text[end - 1])) end--;
        }
        else
        {
            while (start > 0 && IsWordChar(text[start - 1])) start--;
            while (end < text.Length && IsWordChar(text[end])) end++;
        }
        int caret = SelectionStart;
        bool hadSelection = SelectionLength > 0;

        // Already wrapped? Look at the run of marks on each side of the words ("**_" and "_**" for bold italic):
        // this mark is either the inner pair or the outer pair. A selection may also include the marks itself.
        int leadStart = start, trailEnd = end;
        while (leadStart > 0 && text[leadStart - 1] is '*' or '_') leadStart--;
        while (trailEnd < text.Length && text[trailEnd] is '*' or '_') trailEnd++;
        string lead = text[leadStart..start], trail = text[end..trailEnd];
        string? keptLead = null, keptTrail = null;
        if (lead.EndsWith(mark) && trail.StartsWith(mark)) (keptLead, keptTrail) = (lead[..^mark.Length], trail[mark.Length..]);
        else if (lead.StartsWith(mark) && trail.EndsWith(mark)) (keptLead, keptTrail) = (lead[mark.Length..], trail[..^mark.Length]);
        else if (end - start > 2 * mark.Length && text[start..end] is var s && s.StartsWith(mark) && s.EndsWith(mark))
            (leadStart, trailEnd, keptLead, keptTrail, start, end) = (start, end, "", "", start + mark.Length, end - mark.Length);
        if (keptLead is not null)
        {
            var words = text[start..end];
            var replacement = keptLead + words + keptTrail;
            Select(leadStart, trailEnd - leadStart);
            Paste(replacement);
            int wordsAt = leadStart + keptLead.Length;
            if (hadSelection) Select(wordsAt, words.Length);
            else Select(Math.Clamp(caret - (start - wordsAt), wordsAt, wordsAt + words.Length), 0);
            Announce?.Invoke(words.Length == 0 ? $"{name} removed" : $"{name} removed: {Spoken(words)}");
            return;
        }

        if (start == end && hadSelection)
        {
            // Only line breaks or spaces are selected (Shift+Down from the end of a line onto a blank line).
            Announce?.Invoke($"No words selected, so nothing was made {name.ToLowerInvariant()}");
            return;
        }
        if (start == end)
        {
            Select(caret, 0);
            Paste(mark + mark);
            Select(caret + mark.Length, 0);
            Announce?.Invoke($"{name}, type the words");
        }
        else
        {
            var words = text[start..end];
            Select(start, end - start);
            Paste(mark + words + mark);
            if (hadSelection) Select(start + mark.Length, words.Length);
            else Select(caret + mark.Length, 0);
            // Say the words, so a selection that reached into the wrong line is heard straight away. (Selecting from
            // the end of a line with Shift+Down reaches into the next line, and NVDA only says "selected" for blank lines.)
            Announce?.Invoke($"{name}: {Spoken(words)}");
        }
    }

    /// <summary>
    /// The second Control+B of "Control+B, type, Control+B": the caret is just before the closing mark, so it moves
    /// past it and typing goes on in plain text. (Without this the second press took the marks away again.)
    /// A closing mark has a word right before it, no word right after it, and an opening mark earlier in the line.
    /// </summary>
    bool StepPastClosingMark(string text, string mark)
    {
        int caret = SelectionStart, runEnd = caret;
        while (runEnd < text.Length && text[runEnd] is '*' or '_') runEnd++;
        var run = text[caret..runEnd];
        if (!run.Contains(mark) || caret == 0 || char.IsWhiteSpace(text[caret - 1]) || text[caret - 1] is '*' or '_') return false;
        if (runEnd < text.Length && IsWordChar(text[runEnd])) return false;
        int lineStart = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        if (!text[lineStart..caret].Contains(mark)) return false;
        Select(run.StartsWith(mark) ? caret + mark.Length : runEnd, 0);
        return true;
    }

    /// <summary>The words as they're announced: on one line, and cut short if long.</summary>
    static string Spoken(string words)
    {
        var one = string.Join(' ', words.Split(new[] { '\r', '\n', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        return one.Length <= 80 ? one : one[..77].TrimEnd() + "...";
    }

    static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c is '\'' or '’';

    // A mark counts only when it touches a word on the inside and has a space, punctuation or the line's edge
    // outside, so "5*3", "2 * 3" and "my_report_final" stay plain. The lookbehinds see HTML-encoded text, where
    // "&amp;" ends in ";", which is fine.
    [GeneratedRegex(@"(?<![\w*])\*\*(?=\S)(.+?)(?<=\S)\*\*(?![\w*])")]
    private static partial Regex BoldPattern();

    [GeneratedRegex(@"(?<![\w*])\*(?=[^\s*])(.+?)(?<=[^\s*])\*(?![\w*])")]
    private static partial Regex StarItalicPattern();

    [GeneratedRegex(@"(?<![\w_])_(?=[^\s_])(.+?)(?<=[^\s_])_(?![\w_])")]
    private static partial Regex UnderscoreItalicPattern();

    /// <summary>HTML for a line's words, with bold and italic marks turned into &lt;b&gt; and &lt;i&gt;.</summary>
    public static string InlineHtml(string words)
    {
        var html = WebUtility.HtmlEncode(words);
        html = BoldPattern().Replace(html, "<b>$1</b>");
        html = StarItalicPattern().Replace(html, "<i>$1</i>");
        return UnderscoreItalicPattern().Replace(html, "<i>$1</i>");
    }

    /// <summary>Enter in a list item starts the next item; Enter on an empty item ends the list, as in Word.</summary>
    bool ContinueList()
    {
        int caret = SelectionStart;
        var line = LineAt(caret);
        var mark = MarkOf(LineText(line));
        if (mark.Kind is not (LineKind.Bullet or LineKind.Number) || caret <= line.Start) return false;

        if (LineText(line)[mark.Length..].Trim().Length == 0 && SelectionLength == 0)
        {
            Select(line.Start, line.End - line.Start);
            Paste("");
            Announce?.Invoke("List ended");
            return true;
        }
        if (caret < line.Start + mark.Length) return false;

        var next = mark.Kind == LineKind.Bullet ? $"{mark.Symbol} " : $"{mark.Level + 1}{mark.Symbol} ";
        Paste("\r\n" + next);
        return true;
    }

    /// <summary>Control+Backspace deletes the word before the caret. A plain text box would type a box character instead.</summary>
    void DeleteWordBefore()
    {
        if (SelectionLength > 0) { Paste(""); return; }
        var text = Text;
        int end = SelectionStart, start = end;
        while (start > 0 && text[start - 1] is ' ' or '\t') start--;
        if (start > 0 && text[start - 1] == '\n') start -= start > 1 && text[start - 2] == '\r' ? 2 : 1;
        else
        {
            if (start > 0 && !char.IsLetterOrDigit(text[start - 1])) start--;
            else while (start > 0 && char.IsLetterOrDigit(text[start - 1])) start--;
        }
        Select(start, end - start);
        Paste("");
    }

    // ---- Keys ----

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.Shift | Keys.D8: ToggleBullets(); return true;
            case Keys.Control | Keys.Shift | Keys.D7: ToggleNumbers(); return true;
            case Keys.Control | Keys.Alt | Keys.D0: SetHeading(0); return true;
            case Keys.Control | Keys.Alt | Keys.D1: SetHeading(1); return true;
            case Keys.Control | Keys.Alt | Keys.D2: SetHeading(2); return true;
            case Keys.Control | Keys.Alt | Keys.D3: SetHeading(3); return true;
            case Keys.Control | Keys.Alt | Keys.D4: SetHeading(4); return true;
            case Keys.Control | Keys.Alt | Keys.D5: SetHeading(5); return true;
            case Keys.Control | Keys.Back: DeleteWordBefore(); return true;
            case Keys.Control | Keys.B: ToggleBold(); return true;
            case Keys.Control | Keys.I: ToggleItalic(); return true; // a plain text box would type a tab
            // Text copied from web pages can have bare "\n" line breaks, which a plain text box doesn't show as new lines.
            case Keys.Control | Keys.V:
            case Keys.Shift | Keys.Insert:
                if (Clipboard.ContainsText()) Paste(Clipboard.GetText().ReplaceLineEndings("\r\n"));
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if ((e.KeyCode == Keys.Enter && e.Modifiers == Keys.None && ContinueList())
            || (e.KeyData == (Keys.Shift | Keys.Down) && SelectToEdge(down: true))
            || (e.KeyData == (Keys.Shift | Keys.Up) && SelectToEdge(down: false)))
        {
            e.Handled = e.SuppressKeyPress = true;
            return;
        }
        base.OnKeyDown(e);
    }

    /// <summary>
    /// Shift+Down on the last line selects to the end of the text, and Shift+Up on the first line to the start, as in
    /// Word. A plain text box does nothing there, so "Home, Shift+Down" couldn't select the last line.
    /// The selection is assumed to grow from its start going down and from its end going up.
    /// </summary>
    bool SelectToEdge(bool down)
    {
        int start = SelectionStart, end = start + SelectionLength;
        if (down ? GetLineFromCharIndex(end) != GetLineFromCharIndex(TextLength) || end == TextLength
                 : GetLineFromCharIndex(start) != 0 || start == 0)
            return false;
        // EM_SETSEL keeps the caret at its second position, so the next Shift+arrow moves the right end.
        SendMessage(Handle, EM_SETSEL, down ? start : end, down ? TextLength : 0);
        ScrollToCaret();
        return true;
    }

    const int EM_SETSEL = 0xB1;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, nint wParam, nint lParam);

    // ---- Proofreading ----

    /// <summary>
    /// Applies changes worked out on <see cref="BodyText"/>. Only the stretch from the first change to the last is
    /// replaced, in one step, so a single Control+Z undoes all of them.
    /// </summary>
    public void ApplyChanges(IReadOnlyList<Proofread.TextChange> changes)
    {
        if (changes.Count == 0) return;
        var before = BodyText;
        int from = changes.Min(c => c.Start), to = changes.Max(c => c.Start + c.Length);
        var after = Proofread.TextDiff.Apply(before, changes);
        int delta = after.Length - before.Length;

        int caret = ToBodyOffset(SelectionStart);
        caret = caret <= from ? caret : caret >= to ? caret + delta : to + delta;

        Select(ToTextOffset(before, from), ToTextOffset(before, to) - ToTextOffset(before, from));
        Paste(after[from..(to + delta)].Replace("\n", "\r\n"));
        Select(ToTextOffset(after, Math.Clamp(caret, 0, after.Length)), 0);
    }

    int ToBodyOffset(int textOffset) => textOffset - Text[..Math.Min(textOffset, TextLength)].Count(c => c == '\r');

    static int ToTextOffset(string body, int bodyOffset) => bodyOffset + body[..bodyOffset].Count(c => c == '\n');

    // ---- Export ----

    /// <summary>The body as email HTML plus the plain-text version for mail apps that don't show HTML.</summary>
    public (string Html, string Text) Export() => Export(BodyText);

    public static (string Html, string Text) Export(string body)
    {
        var html = new StringBuilder();
        var plain = new StringBuilder();
        string? openList = null;

        foreach (var line in body.Split('\n'))
        {
            var mark = MarkOf(line);
            var words = line[mark.Length..];
            string? listTag = mark.Kind switch { LineKind.Bullet => "ul", LineKind.Number => "ol", _ => null };

            if (listTag != openList)
            {
                if (openList is not null) html.Append($"</{openList}>");
                if (listTag == "ol" && mark.Level != 1) html.Append($"<ol start=\"{mark.Level}\">");
                else if (listTag is not null) html.Append($"<{listTag}>");
                openList = listTag;
            }

            var inner = InlineHtml(words);
            switch (mark.Kind)
            {
                case LineKind.Bullet:
                    html.Append("<li>").Append(inner).Append("</li>");
                    plain.Append(Bullet).Append(words);
                    break;
                case LineKind.Number:
                    html.Append("<li>").Append(inner).Append("</li>");
                    plain.Append(line);
                    break;
                case LineKind.Heading:
                    html.Append($"<h{mark.Level}>").Append(inner).Append($"</h{mark.Level}>");
                    plain.Append(words);
                    break;
                default:
                    html.Append(line.Length > 0 ? $"<div>{inner}</div>" : "<div><br></div>");
                    plain.Append(line);
                    break;
            }
            plain.Append('\n');
        }
        if (openList is not null) html.Append($"</{openList}>");
        return ($"<div dir=\"ltr\">{html}</div>", plain.ToString().TrimEnd('\n'));
    }
}
