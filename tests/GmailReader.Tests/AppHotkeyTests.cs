namespace GmailReader.Tests;

public class AppHotkeyTests
{
    [Theory]
    [InlineData(Keys.Control | Keys.Alt | Keys.Shift | Keys.G, "Control+Alt+Shift+G", "CTRL+ALT+SHIFT+G")]
    [InlineData(Keys.Control | Keys.Alt | Keys.D5, "Control+Alt+5", "CTRL+ALT+5")]
    [InlineData(Keys.Alt | Keys.F9, "Alt+F9", "ALT+F9")]
    public void DescribesKeysForSpeechAndForTheShortcutFile(Keys keys, string spoken, string shortcut)
    {
        Assert.Equal(spoken, AppHotkey.Describe(keys));
        Assert.Equal(shortcut, AppHotkey.ForShortcutFile(keys));
    }

    [Theory]
    [InlineData(Keys.Control | Keys.Alt | Keys.Shift | Keys.G, true)]
    [InlineData(Keys.Alt | Keys.F9, true)]
    [InlineData(Keys.G, false)]                              // would swallow typing
    [InlineData(Keys.Shift | Keys.G, false)]                 // capital G
    [InlineData(Keys.Control | Keys.Alt | Keys.ShiftKey, false)] // still holding modifiers
    public void NeedsControlOrAltAndARealKey(Keys keys, bool valid) => Assert.Equal(valid, AppHotkey.IsValid(keys));

    [Fact]
    public void DefaultIsValid() => Assert.True(AppHotkey.IsValid(AppHotkey.Default));
}
