# Gmail Reader: notes for Claude

An accessible multi-account Gmail client for Windows, built for a user who reads with NVDA speech and a Mantis Q40 braille display. Everything must work from the keyboard alone, with plain native WinForms controls. See README.md for the full key list.

## Status (2026-12-07)
- All features from the original plan are built: inbox, thread and message views, compose with formatting and attachments, autocomplete, multiple accounts, search, archive/trash/star, downloads, "awaiting reply" reminders, settings.
- Three Gmail accounts are linked: Personal, Medical, IHS.
- The latest build is installed at `src\GmailReader\bin\Debug\net8.0-windows\GmailReader.exe`.
- Branch hotkey-and-accessible-editor adds the open-from-anywhere hotkey and the desktop shortcut, which Claude tested (the key brought the app forward from Notepad; a second launch reused the open copy). The user hasn't commented on them yet. It also contains the reverted WebView2 editor experiment. It's pushed to GitHub but not merged to main. Merge it once the user is happy with the hotkey.
- The same branch has the message body width fix (commit e23591a, see below). The fixed build is installed in bin\Debug. Claude checked it with NVDA's log: full lines are spoken and shown in braille. The user hasn't tried it yet. Ask how plain typing feels before starting on headings and lists again.
- Not yet verified by the user: a fresh formatted test email (headings, lists) sent from the latest build, and whether the Medical and IHS inboxes match Gmail's Primary tab.

## Proofreading (Control+P in compose, added 2026-12-07)
- Sends the whole body, plus the subject for new messages only (`draft.ThreadId is null`), to Claude and applies the fixes with no review step. The user wants no popup; only a spoken count ("Fixed 3 mistakes").
- Runs on the user's Claude subscription through Claude Code's print mode (`Proofread/ClaudeCode.cs`), by the user's choice over an API key. Model `opus`, effort `low`, no tools, empty temp working folder, `--json-schema` for the answer. It uses `%USERPROFILE%\.local\bin\claude.exe` if present, else the newest copy the desktop app keeps under `%LOCALAPPDATA%\Claude-Data\*\claude-code`. Claude Code must be signed in (`claude auth login`).
- Unlike the Proofreader app, privacy isn't a concern here: emails may go to Claude. Accuracy matters more: fix real mistakes using the context, but leave slang, casual wording and run-ons alone (`Proofread/ProofreadPrompt.cs`).
- Fixes are applied word by word (`TextDiff`, `RichTextEditor.ApplyChanges`) inside one TOM edit collection, so formatting survives and one Control+Z undoes them all. The subject uses `TextBox.Paste` so its own Control+Z works. Answers that change the line count or too many words are refused.
- Status: Claude Code was signed in on 2026-12-07 (credentials in `%USERPROFILE%\.claude`). A real proofread takes about 2 to 5 seconds. `LiveProofreadFixesASloppyEmail` runs the real round trip when `GMAILREADER_LIVE_PROOFREAD=1` is set. The user hasn't tried Control+P in the app yet, and Claude couldn't drive the app's window to try it (the user declined screen control of Gmail Reader).
- Signing in again, if ever needed: run `claude.exe auth login` in a Terminal tab. Don't use "Continue with Google": its account box isn't reachable from the keyboard, and clicking it crashed Chrome twice. Use the email box instead. The user's keyboard stays in the Claude app when Chrome opens; Windows+6 (Chrome's taskbar spot then) got them into Chrome.

## User preferences
- Show exactly Gmail's Primary tab: query `in:inbox category:primary`. Never add Promotions or Social. Excluding category labels instead hides real Primary mail. The whole inbox is an opt-in checkbox per account.
- Attachments save straight to the regular Downloads folder.
- Sent mail with no reply shows in the inbox as a one-message "Awaiting reply" thread.
- Compose headings are Ctrl+Alt+1 to 5, with Ctrl+Alt+0 for normal text.
- Push to GitHub after each round of changes, using git, never Claude in Chrome.
- Test thoroughly before handing over. The user tests with NVDA and the Q40.

## Claude app sandbox trap (found 2026-12-07)
Programs Claude starts (from the PowerShell tool or a Terminal tab, even with Start-Process) run inside the Claude app's package, and their `%APPDATA%` writes go to `%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming`. Until 2026-12-07 Gmail Reader had only ever been started that way, so all its data (accounts, tokens, contacts) lived there. When the user started it from the desktop shortcut, it found no accounts. The data was copied to the real `%APPDATA%\GmailReader` (nothing overwritten; the package copy is still there, and its settings.json, from 4:14 PM, wasn't copied because a new one already existed).
- To start the app for the user, launch it through Explorer (`explorer.exe <path to exe>`), never directly.
- To read or change the real `%APPDATA%`, put the commands in a .cmd file and run `explorer.exe <file>.cmd`; have it write its output to a file under `C:\Users\Sarah\Projects`.
- The sandbox's own view of `%APPDATA%\GmailReader` shows the package copy, not the real one.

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
- Body editor: `Compose/RichTextEditor.cs` (TOM via RichTextBox). See "Open problem" below before changing it.
- Open-from-anywhere key: `AppHotkey.cs` (default Control+Alt+Shift+G, set in Settings), `DesktopShortcut.cs` (same key on the desktop shortcut, so it starts the app when it isn't running), single instance in `Program.cs`.
- List item text: `Text/ItemText.cs`. HTML to readable text: `Text/HtmlToText.cs`.
- Run with `--sample` for fake data without signing in.
- To check the running app, read its list items through UI Automation from PowerShell.

## Fixed 2026-12-07 evening: the message body was only 100 pixels wide
The compose window's TableLayoutPanel placed controls in the next free cell, and it skips hidden controls (Bcc, suggestions). Subject and the body slid into the narrow label column, so the body wrapped every two or three words. NVDA reads rich edit lines as screen lines, so arrowing and braille gave two-word fragments. This was true of the original box too, and it's very likely the real cause of the WebView2 "each word on its own line" report below. Every compose row now has explicit cells. `ComposeLayoutTests` guards this. Sample mode can now open compose to try the editor (the compose window still refuses to send from sample accounts).
- How it was found: NVDA restarted with `nvda.exe -r --log-level=12 -f %TEMP%\nvdaio.log` logs every spoken string and braille region. Drive the app with SendKeys from PowerShell, read the log, then restart NVDA with plain `nvda.exe -r` and delete the log. A log path under the long Claude scratchpad folder doesn't work; use a short path.
- The scripts are in `tools\`: `drive.ps1 -Exe <GmailReader.exe> -Log %TEMP%\nvdaio.log` types into the body of a `--sample` copy and prints what NVDA spoke and brailled; `measure.ps1 -Exe <GmailReader.exe>` prints each compose field's on-screen bounds. Run them on a test build (the `--artifacts-path` output), not the user's open copy. PowerShell 5.1 can't run scripts from very long paths, so copy them to a short folder if needed.
- Revisit the heading and list findings below with the full-width box. The short braille line after a heading may also have been this bug.

## Open problem: headings and lists in the compose body (as of 2026-12-07)
The user's complaint with the RichTextBox body: NVDA doesn't read headings or bullets back the way Word does, or reads them in the wrong spot. Bullets don't show after "Bulleted list" is announced. After adding a heading, only about 10 of the Q40's 40 braille cells are used, so there's a lot of panning. The emails that arrive are formatted correctly. The problem is only what the user hears and feels while typing.
- Cause, from NVDA's source: NVDA's rich edit support (TOM) reports only font name, size, bold and so on, never heading levels or lists. Rich edit bullets are drawn, not part of the text, so NVDA can't show them. The short braille line after a heading is most likely the large heading font together with NVDA's rich edit line handling. This wasn't confirmed.
- Tried and rolled back, on branch hotkey-and-accessible-editor (commits fd47a2d, d7ccf47; the code is still in history): an Edge WebView2 editor (`HtmlEditor.cs` and `editor.html`).
  - First version: a contenteditable div inside a page. NVDA went into browse mode, braille showed "message body edt", Enter behaved badly, and "end" (end of the edit field) appeared after the text.
  - Second version: the whole page in designMode, so NVDA stays in focus mode. The user then reported that each word seemed to sit on its own line and needed arrowing to review. The DOM was fine: typing real keys "Hello there my friend" gave a single `<div>Hello there my friend</div>`. So the split is in how NVDA or Chromium's accessibility reports lines for a designMode document, most likely NVDA's compound text treating pieces as separate lines. This wasn't diagnosed further.
  - The user asked for the original text box back. Don't retry WebView2 without a clear plan, and have the user test a small prototype before replacing the editor again.
- Ideas not yet tried, while keeping the RichTextBox:
  - Make the formatting part of the text, as Word's braille shows it: for example, insert a real "• " or "1. " at the start of list lines instead of rich edit bullets, and keep heading lines at the normal font size, marking them with bold plus a paragraph style, so the braille line isn't cut short.
  - Announce the line's heading level or list on arrow movement through the app's own speech (nvdaControllerClient).
- The user wants to stay in focus mode always, with a plain box like Word. No browse mode.
