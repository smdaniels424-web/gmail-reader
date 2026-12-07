using System.Text.RegularExpressions;
using GmailReader.Contacts;
using GmailReader.Nvda;
using MimeKit;

namespace GmailReader.Compose;

/// <summary>
/// The compose window. Tab order: From, To, Cc, (Bcc), Subject, message body, attachments, buttons.
/// Control+Enter sends, Control+Shift+A attaches files, Control+Shift+B shows Bcc, Escape discards.
/// In an address field, suggestions appear as you type; Down arrow moves into them and Enter picks one.
/// </summary>
public sealed partial class ComposeForm : Form
{
    const long MaxAttachmentBytes = 25L * 1024 * 1024;

    sealed record AccountItem(Account Account)
    {
        public override string ToString() => $"{Account.Name}, {Account.Me.Email}";
    }

    readonly Draft draft;
    readonly ContactIndex contacts;
    readonly ComboBox fromBox;
    readonly TextBox toBox, ccBox, bccBox, subjectBox;
    readonly Label bccLabel, attachmentsLabel;
    readonly ListBox suggestions, attachmentList;
    readonly HtmlEditor body;
    readonly System.Windows.Forms.Timer suggestTimer = new() { Interval = 250 };

    TextBox? suggestionsFor;
    int tokenStart, tokenEnd;
    bool sending;

    public ComposeForm(Draft draft, IReadOnlyList<Account> accounts, ContactIndex contacts)
    {
        this.draft = draft;
        this.contacts = contacts;
        Text = $"{draft.Title} - Gmail Reader";
        Size = new Size(900, 700);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 11f);
        ShowInTaskbar = false;
        MinimizeBox = false;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(layout);

        fromBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "From" };
        foreach (var account in accounts.Where(a => a.Gmail is not null || a == draft.From)) fromBox.Items.Add(new AccountItem(account));
        fromBox.SelectedItem = fromBox.Items.Cast<AccountItem>().First(i => i.Account == draft.From);
        AddRow(layout, "From", fromBox);

        toBox = RecipientBox("To", draft.To);
        AddRow(layout, "To", toBox);
        ccBox = RecipientBox("Cc", draft.Cc);
        AddRow(layout, "Cc", ccBox);
        bccBox = RecipientBox("Bcc", "");
        bccLabel = AddRow(layout, "Bcc", bccBox);
        bccLabel.Visible = bccBox.Visible = false;

        suggestions = new ListBox { Dock = DockStyle.Fill, Height = 150, IntegralHeight = false, TabStop = false, AccessibleName = "Suggestions", Visible = false };
        suggestions.KeyDown += Suggestions_KeyDown;
        suggestions.DoubleClick += (_, _) => AcceptSuggestion();
        layout.Controls.Add(new Label { AutoSize = true });
        layout.Controls.Add(suggestions);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        subjectBox = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Subject", Text = draft.Subject };
        AddRow(layout, "Subject", subjectBox);

        body = new HtmlEditor { Dock = DockStyle.Fill };
        body.Announce += Say;
        body.Command += BodyCommand;
        AddRow(layout, "Message", body, new RowStyle(SizeType.Percent, 100));

        attachmentList = new ListBox { Dock = DockStyle.Fill, Height = 90, IntegralHeight = false, AccessibleName = "Attachments" };
        attachmentList.KeyDown += AttachmentList_KeyDown;
        attachmentsLabel = AddRow(layout, "Attachments", attachmentList);
        RefreshAttachments();

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        AddButton(buttons, "&Send (Control+Enter)", () => _ = SendAsync());
        AddButton(buttons, "A&ttach files (Control+Shift+A)", AttachFiles);
        AddButton(buttons, "&Discard", ConfirmDiscard);
        layout.Controls.Add(buttons);
        layout.SetColumnSpan(buttons, 2);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        suggestTimer.Tick += (_, _) => { suggestTimer.Stop(); UpdateSuggestions(); };

        // Replies start in the body; new messages and forwards start in To.
        ActiveControl = draft.IsReply ? body : toBox;
        Shown += async (_, _) =>
        {
            try { await body.Ready; }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"The message box couldn't start. Gmail Reader needs Microsoft Edge WebView2, which comes with Windows 11.\n\n{ex.Message}",
                    "Compose", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (draft.IsReply) body.FocusEditor();
        };
    }

    /// <summary>Compose window keys pressed while typing in the body, which keeps its own keys.</summary>
    void BodyCommand(string command)
    {
        switch (command)
        {
            case "send": _ = SendAsync(); break;
            case "attach": AttachFiles(); break;
            case "bcc": ToggleBcc(); break;
            case "escape": ConfirmDiscard(); break;
        }
    }

    public bool Sent { get; private set; }
    public Account? SentFrom { get; private set; }

    static Label AddRow(TableLayoutPanel layout, string label, Control control, RowStyle? style = null)
    {
        var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Padding = new Padding(0, 4, 8, 0) };
        layout.Controls.Add(l);
        layout.Controls.Add(control);
        layout.RowStyles.Add(style ?? new RowStyle(SizeType.AutoSize));
        return l;
    }

    static void AddButton(FlowLayoutPanel panel, string text, Action action)
    {
        var button = new Button { Text = text, AutoSize = true, Padding = new Padding(6, 2, 6, 2) };
        button.Click += (_, _) => action();
        panel.Controls.Add(button);
    }

    void Say(string text) => Announcer.Say(ActiveControl ?? this, text);

    // ---- Keyboard ----

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.Enter:
                _ = SendAsync();
                return true;
            case Keys.Control | Keys.Shift | Keys.A:
                AttachFiles();
                return true;
            case Keys.Control | Keys.Shift | Keys.B:
                ToggleBcc();
                return true;
            case Keys.Escape:
                if (suggestions.Visible) { HideSuggestions(); suggestionsFor?.Focus(); return true; }
                ConfirmDiscard();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void ToggleBcc()
    {
        bool show = !bccBox.Visible || bccBox.Text.Trim().Length > 0;
        bccLabel.Visible = bccBox.Visible = show;
        if (show) bccBox.Focus();
        else { toBox.Focus(); Say("Bcc hidden"); }
    }

    void ConfirmDiscard()
    {
        if (sending) return;
        bool hasContent = body.TextLength > 0
            || draft.Attachments.Any(a => a.LocalPath is not null)
            || (draft.ThreadId is null && (toBox.Text.Trim().Length > 0 || subjectBox.Text.Trim().Length > 0));
        if (hasContent && MessageBox.Show(this, "Discard this message?", "Discard", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        Close();
    }

    // ---- Recipient suggestions ----

    TextBox RecipientBox(string name, string text)
    {
        var box = new TextBox { Dock = DockStyle.Fill, AccessibleName = name, Text = text };
        box.TextChanged += (_, _) =>
        {
            if (!box.Focused) return;
            suggestionsFor = box;
            suggestTimer.Stop();
            suggestTimer.Start();
        };
        box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Down && e.Modifiers == Keys.None && suggestions.Visible && suggestionsFor == box)
            {
                suggestions.Focus();
                suggestions.SelectedIndex = 0;
                e.Handled = e.SuppressKeyPress = true;
            }
        };
        box.Leave += (_, _) => BeginInvoke(() => { if (!suggestions.Focused) HideSuggestions(); });
        return box;
    }

    /// <summary>Where the address being typed starts: just after the last comma that isn't inside quotes.</summary>
    public static int TokenStart(string text, int caret)
    {
        int start = 0;
        bool quoted = false;
        for (int i = 0; i < caret && i < text.Length; i++)
        {
            if (text[i] == '"') quoted = !quoted;
            else if (!quoted && (text[i] == ',' || text[i] == ';')) start = i + 1;
        }
        return start;
    }

    [GeneratedRegex(@"[^\s<>,;""]+@[^\s<>,;""]+")]
    private static partial Regex EmailPattern();

    void UpdateSuggestions()
    {
        var box = suggestionsFor;
        if (box is null || !box.Focused) return;
        tokenEnd = box.SelectionStart;
        tokenStart = TokenStart(box.Text, tokenEnd);
        var typed = box.Text[tokenStart..tokenEnd].Trim();
        if (typed.Length == 0) { HideSuggestions(); return; }

        var alreadyAdded = EmailPattern().Matches(string.Join(",", toBox.Text, ccBox.Text, bccBox.Text))
            .Select(m => m.Value).ToList();
        var matches = contacts.Search(typed, alreadyAdded);
        if (matches.Count == 0) { HideSuggestions(); return; }

        bool changed = !suggestions.Visible || suggestions.Items.Count != matches.Count;
        suggestions.BeginUpdate();
        suggestions.Items.Clear();
        foreach (var m in matches) suggestions.Items.Add(new SuggestionItem(m));
        suggestions.EndUpdate();
        suggestions.Visible = true;
        if (changed) Say(matches.Count == 1 ? "1 suggestion" : $"{matches.Count} suggestions");
    }

    sealed record SuggestionItem(ContactEntry Entry)
    {
        public override string ToString() => Entry.Display;
    }

    void HideSuggestions()
    {
        suggestTimer.Stop();
        suggestions.Visible = false;
    }

    void Suggestions_KeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Enter or Keys.Tab:
                AcceptSuggestion();
                break;
            case Keys.Up when suggestions.SelectedIndex <= 0:
                suggestionsFor?.Focus();
                break;
            default:
                return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }

    void AcceptSuggestion()
    {
        if (suggestionsFor is not { } box || suggestions.SelectedItem is not SuggestionItem item) return;
        var text = box.Text;
        var before = text[..tokenStart].TrimEnd();
        if (before.Length > 0) before += " ";
        var inserted = before + item.Entry.Address + ", ";
        box.Text = inserted + text[tokenEnd..].TrimStart(' ', ',', ';');
        HideSuggestions();
        box.Focus();
        box.SelectionStart = inserted.Length;
        box.SelectionLength = 0;
        Say($"Added {item.Entry.Display}");
    }

    // ---- Attachments ----

    void RefreshAttachments()
    {
        attachmentList.BeginUpdate();
        attachmentList.Items.Clear();
        foreach (var a in draft.Attachments)
        {
            string size = a.LocalPath is null ? "from the original email" : FormatSize(new FileInfo(a.LocalPath).Length);
            attachmentList.Items.Add($"{a.FileName}, {size}. Press Delete to remove.");
        }
        attachmentList.EndUpdate();
        attachmentsLabel.Visible = attachmentList.Visible = draft.Attachments.Count > 0;
    }

    static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => $"{bytes / 1024.0:0} KB",
        _ => $"{bytes / (1024.0 * 1024):0.0} MB",
    };

    void AttachFiles()
    {
        using var dialog = new OpenFileDialog { Title = "Attach files", Multiselect = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        foreach (var path in dialog.FileNames)
            draft.Attachments.Add(new ComposeAttachment { FileName = Path.GetFileName(path), LocalPath = path });
        RefreshAttachments();
        Say(dialog.FileNames.Length == 1 ? $"Attached {Path.GetFileName(dialog.FileName)}" : $"Attached {dialog.FileNames.Length} files");
    }

    void AttachmentList_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Delete || attachmentList.SelectedIndex < 0) return;
        int index = attachmentList.SelectedIndex;
        var removed = draft.Attachments[index];
        draft.Attachments.RemoveAt(index);
        RefreshAttachments();
        if (attachmentList.Items.Count > 0) attachmentList.SelectedIndex = Math.Min(index, attachmentList.Items.Count - 1);
        else body.Focus();
        Say($"Removed {removed.FileName}");
        e.Handled = true;
    }

    // ---- Sending ----

    List<MailboxAddress>? Recipients(TextBox box)
    {
        var list = Draft.ParseRecipients(box.Text, out var problem);
        if (list is null)
        {
            if (!box.Visible) { bccLabel.Visible = box.Visible = true; }
            box.Focus();
            MessageBox.Show(this, $"The {box.AccessibleName} field {problem}.", "Can't send", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        return list;
    }

    async Task SendAsync()
    {
        if (sending) return;
        var sender = ((AccountItem)fromBox.SelectedItem!).Account;
        if (sender.Gmail is null) { Say("Sample accounts can't send mail."); return; }

        var to = Recipients(toBox);
        if (to is null) return;
        var cc = Recipients(ccBox);
        if (cc is null) return;
        var bcc = Recipients(bccBox);
        if (bcc is null) return;
        if (to.Count + cc.Count + bcc.Count == 0)
        {
            toBox.Focus();
            MessageBox.Show(this, "Add at least one recipient.", "Can't send", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (subjectBox.Text.Trim().Length == 0 && MessageBox.Show(this, "Send without a subject?", "No subject",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            subjectBox.Focus();
            return;
        }

        sending = true;
        Say("Sending");
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var files = new List<(string, byte[])>();
            foreach (var a in draft.Attachments) files.Add((a.FileName, await a.ReadAsync(timeout.Token)));
            if (files.Sum(f => (long)f.Item2.Length) > MaxAttachmentBytes)
            {
                MessageBox.Show(this, "The attachments add up to more than Gmail's 25 MB limit. Remove some and try again.",
                    "Can't send", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var (html, text) = await body.ExportAsync();
            var message = draft.Build(to, cc, bcc, subjectBox.Text.Trim(), html, text, files);
            await sender.Gmail.SendAsync(message, draft.ThreadIdFor(sender), timeout.Token);
            Sent = true;
            SentFrom = sender;
            sending = false;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"The message wasn't sent.\n\n{ex.Message}", "Can't send", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            sending = false;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (sending) e.Cancel = true;
        base.OnFormClosing(e);
    }
}
