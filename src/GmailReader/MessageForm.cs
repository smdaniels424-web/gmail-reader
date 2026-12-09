using GmailReader.Text;

namespace GmailReader;

/// <summary>
/// One message in full. Tab order: From, To, Cc, Date, Subject, body, attachments, buttons.
/// Focus starts in the body; Shift+Tab goes back up to the headers. Escape closes.
/// </summary>
public sealed class MessageForm : Form
{
    readonly Action<MailAction, Control> onAction;

    /// <param name="onAction">Reply, reply all, forward or download all, with the control to announce from.</param>
    /// <param name="onSaveAttachment">Downloads one attachment, when Enter is pressed on it in the list.</param>
    public MessageForm(EmailMessage message, string subject, Action<MailAction, Control> onAction, Action<AttachmentInfo, Control> onSaveAttachment)
    {
        this.onAction = onAction;
        subject = ItemText.SubjectOrPlaceholder(subject);
        Text = $"{message.From.Name}: {subject}";
        Size = new Size(850, 650);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 11f);
        ShowInTaskbar = false;
        MinimizeBox = false;
        KeyPreview = true;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(layout);

        AddField(layout, "From", message.From.ToString());
        AddField(layout, "To", string.Join("; ", message.To));
        if (message.Cc.Count > 0) AddField(layout, "Cc", string.Join("; ", message.Cc));
        AddField(layout, "Date", message.Date.ToString("dddd, MMMM d, yyyy, h:mm tt"));
        AddField(layout, "Subject", subject);

        var body = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = SystemColors.Window,
            Dock = DockStyle.Fill,
            AccessibleName = "Message body",
            Text = message.Body.Replace("\r\n", "\n").Replace("\n", "\r\n"),
        };
        AddRow(layout, "Message body", body, new RowStyle(SizeType.Percent, 100));

        if (message.Attachments.Count > 0)
        {
            var attachments = new ListBox { Dock = DockStyle.Fill, Height = 80, IntegralHeight = false, AccessibleName = "Attachments" };
            attachments.Items.AddRange(message.Attachments.Select(a => (object)$"{a.FileName}. Press Enter to download.").ToArray());
            attachments.SelectedIndex = 0;
            attachments.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter || attachments.SelectedIndex < 0) return;
                onSaveAttachment(message.Attachments[attachments.SelectedIndex], attachments);
                e.Handled = e.SuppressKeyPress = true;
            };
            AddRow(layout, "Attachments", attachments, new RowStyle(SizeType.AutoSize));
        }

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        AddButton(buttons, "&Reply", MailAction.Reply);
        AddButton(buttons, "Reply &all", MailAction.ReplyAll);
        AddButton(buttons, "&Forward", MailAction.Forward);
        if (message.Attachments.Count > 0) AddButton(buttons, "&Download all attachments", MailAction.DownloadAttachments);
        AddButton(buttons, "&Print to PDF", MailAction.Print);
        layout.Controls.Add(buttons);
        layout.SetColumnSpan(buttons, 2);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        ActiveControl = body;
        body.SelectionStart = 0;
    }

    static void AddField(TableLayoutPanel layout, string label, string value)
    {
        var box = new TextBox { ReadOnly = true, BackColor = SystemColors.Window, Dock = DockStyle.Fill, AccessibleName = label, Text = value };
        AddRow(layout, label, box, new RowStyle(SizeType.AutoSize));
    }

    static void AddRow(TableLayoutPanel layout, string label, Control control, RowStyle style)
    {
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Padding = new Padding(0, 4, 8, 0) });
        layout.Controls.Add(control);
        layout.RowStyles.Add(style);
    }

    void AddButton(FlowLayoutPanel panel, string text, MailAction action)
    {
        var button = new Button { Text = text, AutoSize = true, Padding = new Padding(6, 2, 6, 2) };
        button.Click += (_, _) => onAction(action, button);
        panel.Controls.Add(button);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        MailAction? action = e.KeyChar switch
        {
            'r' => MailAction.Reply,
            'a' => MailAction.ReplyAll,
            'f' => MailAction.Forward,
            'd' => MailAction.DownloadAttachments,
            'p' => MailAction.Print,
            'l' => MailAction.Links,
            _ => null,
        };
        if (action is { } a)
        {
            e.Handled = true;
            onAction(a, ActiveControl ?? this);
            return;
        }
        base.OnKeyPress(e);
    }
}
