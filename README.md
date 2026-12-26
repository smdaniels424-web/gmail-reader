# Gmail Reader

A small personal Windows email app for Gmail, built to work smoothly with the NVDA screen reader and refreshable braille displays (tested with a HumanWare Mantis Q40).

- Each inbox is a plain list. Every item holds the sender, date, subject, attachment count and the full latest message, so you can pan through it in braille without opening anything.
- Up to nine linked Gmail accounts. Switch with Alt+Left/Right or Control+1 to 9.
- Gmail-style single-letter shortcuts, a simple compose window with headings and lists you can read in braille as you type, and recipient suggestions from everyone you've emailed.

The homepage and privacy policy that Google requires are `index.html` and `privacy.html` at the top of this repository, published with GitHub Pages at https://smdaniels424-web.github.io/gmail-reader/.

## Keys

| Key | Action |
|---|---|
| Up/Down, or j/k | Move through conversations or messages. Down on the last one loads older mail |
| Enter | Open a conversation, then a message |
| Escape, Backspace or u | Go back. From an inbox, goes to the home screen: a list of your accounts' inboxes and Settings, where Enter goes to the item |
| Alt+Left / Alt+Right, Control+1 to 9 | Switch account |
| c | Compose |
| r / a / f | Reply / reply all / forward (in the inbox: the latest message; in a conversation: the selected one) |
| d | Download all attachments (the whole conversation in the inbox, or one message) |
| l | In a conversation or the message window: a list of the links in the message, each read as its words then the site. Enter opens one, Escape closes the list. With no links, it just says so |
| p | Save a neatly laid out PDF in the download folder: the whole conversation in the inbox or search results, or the selected message in a conversation or the message window |
| e | Archive, or remove a "Sent to" reminder (your sent messages nobody has answered yet) |
| Shift+E | Archive every conversation loaded in the inbox from the same sender as the selected one |
| i | Move back to the inbox (from archive, trash or spam) and unmute if muted. Handy in search results |
| # | Move to trash |
| Control+Z | Undo the last action in this account: archive, trash, removing a reminder, star, read or unread, or moving to the inbox. The conversation goes back where it was and is selected. Press again to undo the one before. Actions are remembered until Gmail Reader closes |
| s | Star or unstar |
| Shift+I / Shift+U | Mark read / unread |
| / | Search (Gmail search terms work) |
| Control+R or F5 | Check for new mail, as refresh in Chrome |
| Control+comma | Settings |
| F1 | A list of every hot key, in groups (also the "Show all hot keys" button in Settings). Enter opens a group, Escape or Backspace goes back |
| Alt+F4 | Close the window. Gmail Reader keeps running and checking for new mail |
| Shift+F10 | A menu with "Hide the window" and "Quit Gmail Reader" |
| Control+Alt+Shift+G, from any program | Start Gmail Reader, or bring it forward (change it or turn it off in Settings) |

The first time it runs, Gmail Reader puts a "Gmail Reader" shortcut on the desktop, and the key above is that shortcut's key. Only one copy runs at a time; starting it again, from the shortcut or its key, brings the open one to the front.

Alt+F4 only closes the window: it's gone from Alt+Tab, but Gmail Reader keeps running in the system tray and quietly checks for new mail, so it's there when you come back. NVDA says "Still running. Control+Alt+Shift+G opens it." That key, or Enter on "Gmail Reader" in the system tray, brings the window back on the inbox. To quit for real, choose "Quit Gmail Reader" in the Shift+F10 menu or the tray icon's menu. `GmailReader.exe --quit` does the same from a command line.

Gmail lets each account make only so many requests a minute. If it says to slow down while you're sending, Gmail Reader says so, waits a minute and sends again by itself, up to three tries. Escape stops the wait and leaves the message open.

In the compose window:

| Key | Action |
|---|---|
| Control+Enter | Send |
| Control+Shift+A | Attach files |
| Control+Shift+B | Show Bcc |
| Control+Shift+8 / 7 | Bulleted / numbered list on or off for the line (or every selected line) |
| Control+Alt+1 to 5, Control+Alt+0 | Heading 1 to 5, normal text |
| Control+B / Control+I | Bold / italic on or off for the word at the cursor or the selection. With no word there, types the marks ready to fill |
| Enter in a list item | Start the next item. Enter on an empty item ends the list |
| Control+Backspace | Delete the word before the cursor |
| Control+P | Proofread the whole message (and the subject of a new message) with Claude. Fixes go straight in; Control+Z in the body or subject undoes them |
| Escape or Alt+F4 | Discard (asks first), or stop waiting to send again |

The message body is a plain text box, the kind classic Notepad uses, because it's the most reliable kind for braille: cursor routing lands where you press. Formatting is a visible mark at the start of a line, so you can read it in braille and type it yourself instead of using the keys:

| Line starts with | Sent as |
|---|---|
| `# ` to `##### ` | Heading 1 to 5 |
| `• `, `- ` or `* ` | Bulleted list item |
| `1. ` or `1) ` | Numbered list item (numbered from the first item's number) |

The marks need the space after them, so "#hashtag" or "-5 degrees" stay ordinary text.

Bold and italic are marks around words: `**bold**`, and `_italic_` or `*italic*`. A mark only counts when it touches a word on the inside and has a space, punctuation or the line's edge on the outside, so "5*3" and "my_report_final" stay as they are.

Settings opens on a list of sections (Accounts, Checking for new mail, Inbox and lists, Downloads, Opening Gmail Reader, Hot keys). Enter opens one, Escape goes back to the list, and Escape again closes Settings.

Proofreading runs through Claude Code on your Claude subscription, so Claude Code must be on the computer and signed in once (`claude auth login`). Gmail Reader uses the standalone install in `%USERPROFILE%\.local\bin` if there is one, otherwise the copy that comes with the Claude desktop app.

## Building

Requires the .NET 8 SDK on Windows.

```
dotnet build GmailReader.sln
dotnet test GmailReader.sln
```

Start with `--sample` to try it with made-up mail instead of real accounts.

To use real Gmail you need your own Google Cloud OAuth client. See `Google setup guide.txt`. The client file and sign-in tokens are stored in `%APPDATA%\GmailReader`, never in this repository. Tokens are encrypted for your Windows account.
