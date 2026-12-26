namespace GmailReader;

public sealed record KeyItem(string Action, string Keys)
{
    public override string ToString() => $"{Action}: {Keys}";
}

public sealed record KeyGroup(string Name, IReadOnlyList<KeyItem> Items)
{
    public override string ToString() => $"{Name}, {Items.Count} keys";
}

/// <summary>Every hot key in the app, in groups, for the list in <see cref="KeysForm"/>. Keep in step with README.md.</summary>
public static class KeyList
{
    public static IReadOnlyList<KeyGroup> Groups(Keys shortcutKey) => new KeyGroup[]
    {
        new("Inbox and conversations", new KeyItem[]
        {
            new("Move through conversations or messages", "Up and Down arrows, or J and K. Down on the last conversation loads older mail"),
            new("Open a conversation, then a message", "Enter"),
            new("Go back", "Escape, Backspace or U"),
            new("Home screen, with every account and Settings", "Escape in an inbox. Enter goes to the item"),
            new("Next or previous account", "Alt+Right Arrow or Alt+Left Arrow"),
            new("Go to account 1 to 9", "Control+1 to Control+9"),
            new("Compose a new message", "C"),
            new("Reply", "R"),
            new("Reply all", "A"),
            new("Forward", "F"),
            new("Download all attachments", "D"),
            new("Save the conversation as a PDF in Downloads. In a conversation, just the selected message", "P"),
            new("List the links in the selected message, in a conversation. Enter opens one", "L"),
            new("Archive, or remove a Sent to reminder", "E"),
            new("Archive everything loaded in the inbox from the same sender", "Shift+E"),
            new("Move back to the inbox, and unmute if muted. Handy in search results", "I"),
            new("Move to trash", "Number sign, Shift+3"),
            new("Undo the last archive, trash, star, read or unread, or move to the inbox. Press again to undo the one before", "Control+Z"),
            new("Star or unstar", "S"),
            new("Mark read", "Shift+I"),
            new("Mark unread", "Shift+U"),
            new("Search", "Slash"),
            new("Check for new mail", "Control+R, or F5"),
            new("Settings", "Control+Comma"),
            new("This list of hot keys", "F1"),
            new("Close the window. Gmail Reader keeps running and checking for new mail", "Alt+F4"),
            new("Quit Gmail Reader", "In the Shift+F10 menu"),
            shortcutKey == Keys.None
                ? new("Start Gmail Reader or bring it forward, from any program", "Off. Turn it on in Settings")
                : new("Start Gmail Reader or bring it forward, from any program", $"{AppHotkey.Describe(shortcutKey)}, the desktop shortcut's key. Change it in Settings"),
        }),
        new("Reading one message", new KeyItem[]
        {
            new("Reply", "R"),
            new("Reply all", "A"),
            new("Forward", "F"),
            new("Download all attachments", "D"),
            new("Download one attachment", "Enter on it in the Attachments list"),
            new("Save the message as a PDF in Downloads", "P"),
            new("List the message's links. Enter opens one", "L"),
            new("Close the message", "Escape"),
        }),
        new("Writing a message", new KeyItem[]
        {
            new("Send", "Control+Enter"),
            new("Attach files", "Control+Shift+A"),
            new("Show Bcc", "Control+Shift+B"),
            new("Proofread the message", "Control+P. Control+Z undoes the fixes"),
            new("Bulleted list on or off", "Control+Shift+8"),
            new("Numbered list on or off", "Control+Shift+7"),
            new("Heading 1 to 5", "Control+Alt+1 to Control+Alt+5"),
            new("Normal text", "Control+Alt+0"),
            new("Bold on or off for the word or selection, shown as two stars each side", "Control+B"),
            new("Italic on or off for the word or selection, shown as an underscore each side", "Control+I"),
            new("Next list item", "Enter in a list item"),
            new("End the list", "Enter on an empty list item"),
            new("Delete the word before the cursor", "Control+Backspace"),
            new("Move into recipient suggestions", "Down Arrow in To, Cc or Bcc"),
            new("Pick a suggestion", "Enter or Tab"),
            new("Remove an attachment", "Delete in the Attachments list"),
            new("Discard the message, or stop waiting to send again", "Escape or Alt+F4"),
        }),
    };
}
