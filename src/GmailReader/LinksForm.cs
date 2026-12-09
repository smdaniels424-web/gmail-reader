using System.Diagnostics;
using GmailReader.Text;

namespace GmailReader;

/// <summary>
/// The links in one message, as a plain list: each reads as its words then the site ("Track your order, ups.com").
/// Enter opens the link in the default browser (or mail app, for email links) and closes the list. Escape closes it.
/// </summary>
public sealed class LinksForm : Form
{
    readonly IReadOnlyList<MailLink> links;
    readonly ListBox list;

    public LinksForm(IReadOnlyList<MailLink> links, string from)
    {
        this.links = links;
        Text = $"Links from {from} - Gmail Reader";
        Size = new Size(850, 450);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 11f);
        ShowInTaskbar = false;
        MinimizeBox = false;

        list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = $"{ItemText.Count(links.Count, "link")}. Press Enter to open one" };
        list.Items.AddRange(links.Cast<object>().ToArray());
        list.SelectedIndex = 0;
        list.KeyDown += (_, e) =>
        {
            if (e.Modifiers != Keys.None) return;
            if (e.KeyCode == Keys.Enter) OpenSelected();
            else if (e.KeyCode == Keys.Escape) Close();
            else return;
            e.Handled = e.SuppressKeyPress = true;
        };
        list.DoubleClick += (_, _) => OpenSelected();
        Controls.Add(list);
        ActiveControl = list;
    }

    /// <summary>Opens a link. Replaceable in tests.</summary>
    public Action<string> Open { get; set; } = url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    /// <summary>The link that was opened, if any.</summary>
    public MailLink? Opened { get; private set; }

    public void OpenSelected()
    {
        if (list.SelectedIndex < 0) return;
        var link = links[list.SelectedIndex];
        try
        {
            Open(link.Url);
            Opened = link;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Couldn't open the link.\n\n{ex.Message}", "Links", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
