using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace GmailReader.Compose;

/// <summary>
/// The message body editor: a standard Windows rich edit box (so NVDA can report formatting)
/// with Gmail and Google Docs shortcuts for bold, italic, lists and headings.
/// Formatting goes through the control's Text Object Model, so the selection never moves
/// and NVDA isn't flooded with "selected" announcements.
/// </summary>
public sealed class RichTextEditor : RichTextBox
{
    const int EM_GETOLEINTERFACE = 0x0400 + 60;
    const int tomTrue = -1, tomFalse = 0, tomToggle = -9999998, tomUndefined = -9999999;
    const int tomParagraph = 4, tomCharFormat = 13;
    const int tomListBullet = 1, tomListNumberAsArabic = 2, tomListPeriod = 0x20000;

    public const float NormalSize = 11f;
    /// <summary>Font size for each heading level, 1 to 5. Index 0 is normal text.</summary>
    static readonly float[] HeadingSizes = { NormalSize, 20f, 17f, 15f, 13f, 12f };

    dynamic? document;

    public RichTextEditor()
    {
        Font = new Font("Segoe UI", NormalSize);
        DetectUrls = false;
        AcceptsTab = false;
    }

    /// <summary>Raised with short status text ("Bold on", "Heading 2") for the screen reader.</summary>
    public event Action<string>? Announce;

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, out IntPtr lParam);

    dynamic Doc
    {
        get
        {
            if (document is not null) return document;
            SendMessage(Handle, EM_GETOLEINTERFACE, IntPtr.Zero, out var unknown);
            try { return document = Marshal.GetObjectForIUnknown(unknown); }
            finally { Marshal.Release(unknown); }
        }
    }

    dynamic SelectionRange => Doc.Range(SelectionStart, SelectionStart + SelectionLength);

    dynamic ParagraphsOfSelection()
    {
        dynamic range = SelectionRange;
        range.Expand(tomParagraph);
        return range;
    }

    // ---- Character formatting ----

    public void ToggleBold() => Say(Toggle(f => f.Bold = tomToggle, f => (int)f.Bold == tomTrue), "Bold");
    public void ToggleItalic() => Say(Toggle(f => f.Italic = tomToggle, f => (int)f.Italic == tomTrue), "Italic");
    public void ToggleUnderline() => Say(Toggle(f => f.Underline = tomToggle, f => (int)f.Underline is not (0 or tomUndefined)), "Underline");

    bool Toggle(Action<dynamic> apply, Func<dynamic, bool> isOn)
    {
        dynamic font = Doc.Selection.Font;
        apply(font);
        return isOn(Doc.Selection.Font);
    }

    void Say(bool on, string what) => Announce?.Invoke($"{what} {(on ? "on" : "off")}");

    // ---- Headings ----

    /// <summary>Heading level of the paragraph the caret is in: 1 to 5, or 0 for normal text.</summary>
    public int CurrentHeading()
    {
        dynamic range = Doc.Range(SelectionStart, SelectionStart);
        range.Expand(tomParagraph);
        return LevelForSize((float)range.Font.Size);
    }

    public void SetHeading(int level, bool announce = true)
    {
        float size = HeadingSizes[level];
        int bold = level > 0 ? tomTrue : tomFalse;
        dynamic paragraphs = ParagraphsOfSelection();
        paragraphs.Font.Size = size;
        paragraphs.Font.Bold = bold;
        // Also set what the next typed characters look like.
        Doc.Selection.Font.Size = size;
        Doc.Selection.Font.Bold = bold;
        if (announce) Announce?.Invoke(level == 0 ? "Normal text" : $"Heading {level}");
    }

    static int LevelForSize(float size)
    {
        for (int level = 1; level < HeadingSizes.Length; level++)
            if (Math.Abs(size - HeadingSizes[level]) < 0.3f) return level;
        return 0;
    }

    // ---- Lists ----

    enum ListKind { None, Bullets, Numbers }

    ListKind CurrentList()
    {
        int type = (int)Doc.Range(SelectionStart, SelectionStart).Para.ListType & 0xFFFF;
        return type switch { 0 => ListKind.None, tomListBullet => ListKind.Bullets, _ => ListKind.Numbers };
    }

    public void ToggleBullets() => SetList(CurrentList() == ListKind.Bullets ? ListKind.None : ListKind.Bullets, announce: true);
    public void ToggleNumbers() => SetList(CurrentList() == ListKind.Numbers ? ListKind.None : ListKind.Numbers, announce: true);

    void SetList(ListKind kind, bool announce)
    {
        dynamic paragraphs = ParagraphsOfSelection();
        paragraphs.Para.ListType = kind switch
        {
            ListKind.Bullets => tomListBullet,
            ListKind.Numbers => tomListNumberAsArabic | tomListPeriod,
            _ => 0,
        };
        if (!announce) return;
        Announce?.Invoke(kind switch
        {
            ListKind.Bullets => "Bulleted list",
            ListKind.Numbers => "Numbered list",
            _ => "List off",
        });
    }

    // ---- Keys ----

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.B: ToggleBold(); return true;
            case Keys.Control | Keys.I: ToggleItalic(); return true;
            case Keys.Control | Keys.U: ToggleUnderline(); return true;
            case Keys.Control | Keys.Shift | Keys.D8: ToggleBullets(); return true;
            case Keys.Control | Keys.Shift | Keys.D7: ToggleNumbers(); return true;
            case Keys.Control | Keys.Alt | Keys.D0: SetHeading(0); return true;
            case Keys.Control | Keys.Alt | Keys.D1: SetHeading(1); return true;
            case Keys.Control | Keys.Alt | Keys.D2: SetHeading(2); return true;
            case Keys.Control | Keys.Alt | Keys.D3: SetHeading(3); return true;
            case Keys.Control | Keys.Alt | Keys.D4: SetHeading(4); return true;
            case Keys.Control | Keys.Alt | Keys.D5: SetHeading(5); return true;
            // Paste as plain text, so text copied from web pages or Word takes on this email's formatting.
            case Keys.Control | Keys.V:
            case Keys.Shift | Keys.Insert:
                Paste(DataFormats.GetFormat(DataFormats.UnicodeText));
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && e.Modifiers == Keys.None)
        {
            // Enter on an empty list item ends the list, like Gmail and Google Docs.
            if (CurrentList() != ListKind.None && CurrentParagraphText().Length == 0)
            {
                SetList(ListKind.None, announce: false);
                Announce?.Invoke("List ended");
                e.SuppressKeyPress = true;
                return;
            }
            // Enter in a heading always starts a new line of normal text, like Gmail and Google Docs.
            // It's done here rather than left to the control so the new line can't end up as heading text.
            if (CurrentHeading() > 0)
            {
                e.SuppressKeyPress = true;
                SelectedText = "\n";
                SetHeading(0, announce: false);
                Announce?.Invoke("Normal text");
                return;
            }
        }
        base.OnKeyDown(e);
    }

    string CurrentParagraphText()
    {
        int caret = SelectionStart;
        var text = Text;
        int start = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        int end = text.IndexOf('\n', caret);
        return text[start..(end < 0 ? text.Length : end)];
    }

    // ---- Proofreading ----

    /// <summary>
    /// Replaces the changed words in place, so the rest of the text keeps its formatting.
    /// All the changes are one step for Control+Z.
    /// </summary>
    public void ApplyChanges(IReadOnlyList<Proofread.TextChange> changes)
    {
        if (changes.Count == 0) return;
        bool grouped = false;
        try { Doc.BeginEditCollection(); grouped = true; }
        catch (Exception e) when (e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
        try
        {
            foreach (var c in changes.OrderByDescending(c => c.Start))
                Doc.Range(c.Start, c.Start + c.Length).Text = c.Replacement;
        }
        finally
        {
            if (grouped) Doc.EndEditCollection();
        }
    }

    // ---- Export ----

    /// <summary>The body as email HTML plus a plain-text version for mail apps that don't show HTML.</summary>
    public (string Html, string Text) Export()
    {
        var text = Text;
        var html = new StringBuilder();
        var plain = new StringBuilder();
        string? openList = null;
        int number = 0;

        int pos = 0;
        while (true)
        {
            int end = text.IndexOf('\n', pos);
            if (end < 0) end = text.Length;
            var line = text[pos..end];

            int listType = (int)Doc.Range(pos, pos).Para.ListType & 0xFFFF;
            string? listTag = listType == 0 ? null : listType == tomListBullet ? "ul" : "ol";
            int level = end > pos ? LevelForSize((float)Doc.Range(pos, pos + 1).Font.Size) : 0;

            if (listTag != openList)
            {
                if (openList is not null) html.Append($"</{openList}>");
                if (listTag is not null) html.Append($"<{listTag}>");
                openList = listTag;
                number = 0;
            }

            var inner = Runs(text, pos, end, insideHeading: level > 0);
            if (listTag is not null)
            {
                html.Append("<li>").Append(inner).Append("</li>");
                plain.Append(listTag == "ul" ? "• " : $"{++number}. ").Append(line).Append('\n');
            }
            else if (level > 0)
            {
                html.Append($"<h{level}>").Append(inner).Append($"</h{level}>");
                plain.Append(line).Append('\n');
            }
            else
            {
                html.Append(line.Length > 0 ? $"<div>{inner}</div>" : "<div><br></div>");
                plain.Append(line).Append('\n');
            }

            if (end >= text.Length) break;
            pos = end + 1;
        }
        if (openList is not null) html.Append($"</{openList}>");
        return ($"<div dir=\"ltr\">{html}</div>", plain.ToString().TrimEnd('\n'));
    }

    string Runs(string text, int start, int end, bool insideHeading)
    {
        var sb = new StringBuilder();
        int pos = start;
        while (pos < end)
        {
            dynamic run = Doc.Range(pos, pos);
            run.MoveEnd(tomCharFormat, 1);
            int runEnd = Math.Min((int)run.End, end);
            if (runEnd <= pos) runEnd = pos + 1;

            dynamic font = Doc.Range(pos, runEnd).Font;
            bool bold = !insideHeading && (int)font.Bold == tomTrue;
            bool italic = (int)font.Italic == tomTrue;
            bool underline = (int)font.Underline is not (0 or tomUndefined);

            var piece = WebUtility.HtmlEncode(text[pos..runEnd]);
            if (underline) piece = $"<u>{piece}</u>";
            if (italic) piece = $"<i>{piece}</i>";
            if (bold) piece = $"<b>{piece}</b>";
            sb.Append(piece);
            pos = runEnd;
        }
        return sb.ToString();
    }
}
