# Gmail Reader: notes for Claude

An accessible multi-account Gmail client for Windows, built for a user who reads with NVDA speech and a Mantis Q40 braille display. Everything must work from the keyboard alone, with plain native WinForms controls (except the compose body, which is a WebView2 editor so NVDA can report headings and lists). See README.md for the full key list.

## Status (2026-12-07)
- All features from the original plan are built: inbox, thread and message views, compose with formatting and attachments, autocomplete, multiple accounts, search, archive/trash/star, downloads, "awaiting reply" reminders, settings.
- Three Gmail accounts are linked: Personal, Medical, IHS.
- The latest build is installed at `src\GmailReader\bin\Debug\net8.0-windows\GmailReader.exe`, and everything is pushed to GitHub.
- Not yet verified by the user: a fresh formatted test email (headings, lists) sent from the latest build, and whether the Medical and IHS inboxes match Gmail's Primary tab.

## User preferences
- Show exactly Gmail's Primary tab: query `in:inbox category:primary`. Never add Promotions or Social. Excluding category labels instead hides real Primary mail. The whole inbox is an opt-in checkbox per account.
- Attachments save straight to the regular Downloads folder.
- Sent mail with no reply shows in the inbox as a one-message "Awaiting reply" thread.
- Compose headings are Ctrl+Alt+1 to 5, with Ctrl+Alt+0 for normal text.
- Push to GitHub after each round of changes, using git, never Claude in Chrome.
- Test thoroughly before handing over. The user tests with NVDA and the Q40.

## Build, test, push
- The .NET 8 SDK is per-user at `%LOCALAPPDATA%\Microsoft\dotnet`.
- The user usually has the app open, which locks bin\Debug. Build and test elsewhere:
  `dotnet test tests\GmailReader.Tests --artifacts-path $env:TEMP\gmailreader-dev`
  Ask before closing the app to install a build to the normal location.
- Git and gh are installed but not on PATH. Run this first:
  `$env:PATH = "$env:LOCALAPPDATA\Programs\MinGit\cmd;$env:LOCALAPPDATA\Programs\GitHubCLI\bin;$env:PATH"`
  gh is logged in as smdaniels424-web. Write commit messages to a temp file and use `git commit -F`.
- Repo: github.com/smdaniels424-web/gmail-reader (public). index.html and privacy.html at the root are the Google sign-in homepage and privacy policy, served by GitHub Pages. Don't remove them.

## Google and Gmail API
- Cloud project gmail-reader-517015, "In production" but unverified. The client file is `%APPDATA%\GmailReader\client_secret.json` (never commit it). Tokens are DPAPI-encrypted in `%APPDATA%\GmailReader`.
- Quota is only 6,000 units per minute per user. Avoid restarting the app back-to-back, and don't add bulk fetches. The thread cache, backoff and one-minute retry exist because of this.

## Code pointers
- Inbox query: `Gmail/GmailAccount.cs` (`PrimaryInboxQuery`, `InboxQuery`).
- Lists and hotkeys: `MainForm.cs`. Message detail: `MessageForm.cs`. Compose: `Compose/`.
- Body editor: `Compose/HtmlEditor.cs` hosts `Compose/editor.html` in Edge WebView2. The whole page is in design mode, so NVDA never offers browse mode (it only does for read-only documents) and the user is always in focus mode. Don't switch back to a contenteditable field inside a page: that gave browse mode, "edt" in braille and text around the field. Keep the script in the head so it isn't part of the editable body. The page handles the formatting keys and exports the email HTML. It replaced a RichTextBox because NVDA's rich edit support reports only fonts, never headings or lists, and rich edit bullets aren't in the text. Don't go back to a rich edit box. Editor tests drive it with real key presses through the DevTools protocol.
- Open-from-anywhere key: `AppHotkey.cs` (default Control+Alt+Shift+G, set in Settings), `DesktopShortcut.cs` (same key on the desktop shortcut, so it starts the app when it isn't running), single instance in `Program.cs`.
- List item text: `Text/ItemText.cs`. HTML to readable text: `Text/HtmlToText.cs`.
- Run with `--sample` for fake data without signing in.
- To check the running app, read its list items through UI Automation from PowerShell.
