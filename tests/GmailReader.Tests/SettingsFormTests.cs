namespace GmailReader.Tests;

[Collection("Editor windows")]
public class SettingsFormTests
{
    static IEnumerable<Control> AllControls(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(c => AllControls(c).Prepend(c));

    static void OnStaThread(Action test)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { test(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw error;
    }

    [Fact]
    public void OpensOnTheListOfSectionsAndEnterOpensOne() => OnStaThread(() =>
    {
        using var form = new SettingsForm();
        form.Show();
        Application.DoEvents();
        var sections = form.Controls.OfType<ListBox>().Single();
        Assert.True(sections.Focused);
        Assert.Equal(new[] { "Accounts", "Checking for new mail", "Inbox and lists", "Downloads", "Opening Gmail Reader", "Hot keys" },
            sections.Items.Cast<object>().Select(i => i.ToString()!.Split(':')[0]));
        Assert.All(form.Controls.OfType<GroupBox>(), g => Assert.False(g.Visible));

        // Enter on Checking for new mail: its page shows and the minutes box has focus.
        sections.SelectedIndex = 1;
        sections.Focus();
        SendKey(sections, Keys.Enter);
        var page = form.Controls.OfType<GroupBox>().Single(g => g.Visible);
        Assert.Equal("Checking for new mail", page.Text);
        Assert.False(sections.Visible);
        Assert.Equal("Check for new mail every, minutes", AllControls(page).Single(c => c.ContainsFocus && c is NumericUpDown).AccessibleName);

        // Escape goes back to the list, still on that section; Escape again closes.
        SendEscape(form);
        Assert.True(sections.Visible);
        Assert.Equal(1, sections.SelectedIndex);
        Assert.All(form.Controls.OfType<GroupBox>(), g => Assert.False(g.Visible));
        SendEscape(form);
        Assert.False(form.Visible);
    });

    /// <summary>
    /// For checking Settings with NVDA (sample mode can't open it): with GMAILREADER_SHOW_SETTINGS=1 the window stays
    /// open for 40 seconds for a script to press keys in. It changes nothing unless a key changes a setting.
    /// </summary>
    [Fact]
    public void ShowForScreenReaderCheck()
    {
        if (Environment.GetEnvironmentVariable("GMAILREADER_SHOW_SETTINGS") != "1") return;
        OnStaThread(() =>
        {
            using var form = new SettingsForm();
            using var timer = new System.Windows.Forms.Timer { Interval = 40_000 };
            timer.Tick += (_, _) => form.Close();
            timer.Start();
            form.ShowDialog();
        });
    }

    static void SendKey(ListBox list, Keys key) =>
        typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(list, new object[] { new KeyEventArgs(key) });

    static void SendEscape(Form form)
    {
        var msg = new Message();
        typeof(Form).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(form, new object[] { msg, Keys.Escape });
        Application.DoEvents();
    }
}
