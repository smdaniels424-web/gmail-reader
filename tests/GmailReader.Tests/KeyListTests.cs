namespace GmailReader.Tests;

[Collection("Editor windows")]
public class KeyListTests
{
    [Fact]
    public void KeysAreInGroupsSmallEnoughToArrowThrough()
    {
        var groups = KeyList.Groups(AppHotkey.Default);
        Assert.True(groups.Sum(g => g.Items.Count) > 30, "with 30 keys or fewer, one plain list would do");
        Assert.All(groups, g => Assert.InRange(g.Items.Count, 1, 30));
        Assert.Equal("Writing a message, 17 keys", groups.Single(g => g.Name == "Writing a message").ToString());
        Assert.Contains(groups[0].Items, i => i.ToString() == "Settings: Control+Comma");
    }

    [Fact]
    public void ShowsTheDesktopShortcutKeyFromSettings()
    {
        Assert.Contains(KeyList.Groups(Keys.Control | Keys.Alt | Keys.M)[0].Items, i => i.Keys.StartsWith("Control+Alt+M,"));
        Assert.Contains(KeyList.Groups(Keys.None)[0].Items, i => i.Keys.StartsWith("Off."));
    }

    [Fact]
    public void EnterOpensAGroupAndEscapeGoesBackThenCloses()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new KeysForm(AppHotkey.Default);
                form.Show();
                Application.DoEvents();
                var lists = form.Controls.OfType<ListBox>().ToList();
                var groups = lists.Single(l => l.Visible);
                Assert.Equal("Inbox and conversations, 24 keys", groups.SelectedItem!.ToString());

                groups.SelectedIndex = 2;
                form.OpenGroup();
                var keys = lists.Single(l => l.Visible);
                Assert.NotSame(groups, keys);
                Assert.Equal("Writing a message, 17 keys", keys.AccessibleName);
                Assert.Equal("Send: Control+Enter", keys.SelectedItem!.ToString());

                form.GoBack();
                Assert.Null(form.OpenedGroup);
                Assert.True(groups.Visible);
                Assert.Equal(2, groups.SelectedIndex); // back on the group just left

                form.GoBack();
                Assert.False(form.Visible);
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw error;
    }
}
