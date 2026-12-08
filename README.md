# Gmail Reader

A small personal Windows email app for Gmail, built to work smoothly with the NVDA screen reader and refreshable braille displays (tested with a HumanWare Mantis Q40).

- Each inbox is a plain list. Every item holds the sender, date, subject, attachment count and the full latest message, so you can pan through it in braille without opening anything.
- Up to nine linked Gmail accounts. Switch with Alt+Left/Right or Control+1 to 9.
- Gmail-style single-letter shortcuts, a simple compose window with Gmail and Google Docs formatting keys, and recipient suggestions from everyone you've emailed.

The homepage and privacy policy that Google requires are `index.html` and `privacy.html` at the top of this repository, published with GitHub Pages at https://smdaniels424-web.github.io/gmail-reader/.

## Keys

| Key | Action |
|---|---|
| Up/Down, or j/k | Move through conversations or messages. Down on the last one loads older mail |
| Enter | Open a conversation, then a message |
| Escape, Backspace or u | Go back |
| Alt+Left / Alt+Right, Control+1 to 9 | Switch account |
| c | Compose |
| r / a / f | Reply / reply all / forward (in the inbox: the latest message; in a conversation: the selected one) |
| d | Download all attachments (the whole conversation in the inbox, or one message) |
| e | Archive, or remove an "Awaiting reply" reminder (your sent messages nobody has answered yet) |
| # | Move to trash |
| s | Star or unstar |
| Shift+I / Shift+U | Mark read / unread |
| / | Search (Gmail search terms work) |
| F5 | Check for new mail |
| Control+comma | Settings |
| Control+Alt+Shift+G, from any program | Open Gmail Reader (change it or turn it off in Settings) |

The first time it runs, Gmail Reader puts a "Gmail Reader" shortcut on the desktop with the same key, so the key also starts the app when it isn't running. Only one copy runs at a time; starting it again brings the open one to the front.

In the compose window:

| Key | Action |
|---|---|
| Control+Enter | Send |
| Control+Shift+A | Attach files |
| Control+Shift+B | Show Bcc |
| Control+B / I / U | Bold / italic / underline |
| Control+Shift+8 / 7 | Bulleted / numbered list |
| Control+Alt+1 to 5, Control+Alt+0 | Heading 1 to 5, normal text |
| Control+P | Proofread the whole message (and the subject of a new message) with Claude. Fixes go straight in; Control+Z in the body or subject undoes them |
| Escape | Discard |

Proofreading runs through Claude Code on your Claude subscription, so Claude Code must be on the computer and signed in once (`claude auth login`). Gmail Reader uses the standalone install in `%USERPROFILE%\.local\bin` if there is one, otherwise the copy that comes with the Claude desktop app.

## Building

Requires the .NET 8 SDK on Windows.

```
dotnet build GmailReader.sln
dotnet test GmailReader.sln
```

Start with `--sample` to try it with made-up mail instead of real accounts.

To use real Gmail you need your own Google Cloud OAuth client. See `Google setup guide.txt`. The client file and sign-in tokens are stored in `%APPDATA%\GmailReader`, never in this repository. Tokens are encrypted for your Windows account.
