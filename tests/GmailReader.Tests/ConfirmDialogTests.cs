namespace GmailReader.Tests;

[Collection("Editor windows")] // open windows compete for focus
public class ConfirmDialogTests
{
    [Fact]
    public void ButtonsSayWhatTheyDoAndNoIsTheSafeChoice()
    {
        (string, string, bool, bool, bool) result = default;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var dialog = new ConfirmDialog("Discard draft?", "Discard this message?", "Yes, discard draft", "No, cancel");
                dialog.Show();
                Application.DoEvents();
                result = (dialog.YesButton.Text, dialog.NoButton.Text, dialog.ActiveControl == dialog.NoButton,
                    dialog.CancelButton == dialog.NoButton, dialog.NoButton.DialogResult == DialogResult.No);
            }
            catch (Exception e) { error = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
        Assert.Equal(("&Yes, discard draft", "&No, cancel", true, true, true), result);
    }
}
