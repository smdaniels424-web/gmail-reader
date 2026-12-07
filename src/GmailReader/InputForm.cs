namespace GmailReader;

/// <summary>A one-question dialog: a label, a text box, OK and Cancel.</summary>
public sealed class InputForm : Form
{
    readonly TextBox box;

    InputForm(string title, string prompt, string initial)
    {
        Text = title;
        Font = new Font("Segoe UI", 11f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(10), Dock = DockStyle.Fill };
        layout.Controls.Add(new Label { Text = prompt, AutoSize = true, MaximumSize = new Size(500, 0) });
        box = new TextBox { Text = initial, Width = 480, AccessibleName = prompt };
        layout.Controls.Add(box);

        var buttons = new FlowLayoutPanel { AutoSize = true };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.AddRange(new Control[] { ok, cancel });
        layout.Controls.Add(buttons);
        Controls.Add(layout);

        AcceptButton = ok;
        CancelButton = cancel;
        ActiveControl = box;
        box.SelectAll();
    }

    /// <summary>Returns the trimmed text, or null if cancelled or left empty.</summary>
    public static string? Ask(IWin32Window owner, string title, string prompt, string initial = "")
    {
        using var form = new InputForm(title, prompt, initial);
        if (form.ShowDialog(owner) != DialogResult.OK) return null;
        var text = form.box.Text.Trim();
        return text.Length == 0 ? null : text;
    }
}
