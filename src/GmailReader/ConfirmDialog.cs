namespace GmailReader;

/// <summary>
/// A yes-or-no question whose buttons say what they do ("Yes, discard draft", "No, cancel"), so the button in
/// braille is enough without the question. A message box can only say "Yes" and "No".
/// "No" has the focus, Escape is "No", and Y or N presses a button, as in a message box.
/// </summary>
public sealed class ConfirmDialog : Form
{
    public ConfirmDialog(string title, string question, string yes, string no)
    {
        Text = $"{title} - Gmail Reader";
        AccessibleRole = AccessibleRole.Dialog; // NVDA then reads the question when the dialog opens
        Font = new Font("Segoe UI", 11f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = MaximizeBox = false;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(12) };
        layout.Controls.Add(new Label { Text = question, AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(3, 3, 3, 12) });
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = Padding.Empty };
        YesButton = new Button { Text = "&" + yes, AutoSize = true, Padding = new Padding(6, 2, 6, 2), DialogResult = DialogResult.Yes };
        NoButton = new Button { Text = "&" + no, AutoSize = true, Padding = new Padding(6, 2, 6, 2), DialogResult = DialogResult.No };
        buttons.Controls.Add(YesButton);
        buttons.Controls.Add(NoButton);
        layout.Controls.Add(buttons);
        Controls.Add(layout);

        CancelButton = NoButton;
        ActiveControl = NoButton;
    }

    public Button YesButton { get; }
    public Button NoButton { get; }

    /// <summary>Asks, and says whether the answer was yes.</summary>
    public static bool Ask(IWin32Window owner, string title, string question, string yes, string no)
    {
        using var dialog = new ConfirmDialog(title, question, yes, no);
        return dialog.ShowDialog(owner) == DialogResult.Yes;
    }
}
