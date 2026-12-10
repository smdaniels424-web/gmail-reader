# Gmail Reader: notes for Claude

An accessible multi-account Gmail client for Windows, built for a user who reads with NVDA speech and a Mantis Q40 braille display. Everything must work from the keyboard alone, with plain native WinForms controls. See README.md for the full key list.

**Before starting, restarting or installing the real app, read "Where the app's data lives" below.** Starting it the wrong way makes the user's accounts seem to disappear.

## About the user
- Blind, uses NVDA and a Q40 braille display, and is not a programmer. Explain in plain language, and never ask them to look at something on screen.
- Wants tools as simple as possible: hotkeys, fixes applied automatically, Control+Z to undo, no review popups.
- Keyboard focus is easy to lose across windows. When a step needs them in another program, check the screen yourself first, give one small step at a time, and tell them exactly what NVDA should say when they're in the right place.

## Status (2026-12-10)
- 2026-12-10: inbox order fixed (see "Inbox order" under Code pointers); Ctrl+B/I announce their words. Installed. Next: the live bold/italic test (see "Open: bold and italic one line low").
- All features from the original plan are built: inbox, thread and message views, compose with headings, lists and attachments, autocomplete, multiple accounts, search, archive/trash/star, downloads, "Sent to" reminders, settings, Control+P proofreading, the open-from-anywhere key and desktop shortcut.
- Added 2026-12-09, at the user's requests: Send retries when Gmail says slow down; F1 hot key list; home screen (Escape in an inbox); date and recipients after the message in list items; "Sent to:" reminders; I (back to inbox, unmute); Shift+E (archive all from sender); P (PDF); Settings in sections; bold and italic; L (links). The app's own registered hotkey was dropped.
- Three Gmail accounts are linked: Personal, Medical, IHS.
- All work is merged into `main` (fast-forward from `hotkey-and-accessible-editor`, 2026-12-09) and pushed. Work on `main` from now on. The user said they're happy with it for now.
- The latest build is installed at `src\GmailReader\bin\Debug\net8.0-windows\GmailReader.exe`. The user starts it from the desktop shortcut.
- Not yet tried by the user: unmuting a real muted conversation with I; the desktop shortcut's key bringing an open app forward without the registered hotkey; bold and italic in braille and in a sent email; Settings' Enter on the home screen's Settings item with real accounts.
- Once on 2026-12-09 the app opened on the home screen instead of the first inbox, probably a key pressed as it opened (only Escape, Backspace or U reach it). The next start was normal. Look into it if it happens again.

## Open: bold and italic one line low (reported 2026-12-09, live test planned 2026-12-10)
- The user's test email "Two Little Requests (Please!)" (sent 2026-12-09 from Personal): the user typed everything, went back, selected lines and pressed Control+B / Control+I, and checked in braille that the marks were on the right lines. Their dad saw bold and italic one line low, and the heading "one or two lines higher".
- What was sent (read from Sent with a temporary diagnostic): the plain-text part, which is the body exactly as in the box, has `**…**` around "This is supposed to be Italicised." and `_…_` around "This is supposed to be plain text."; "This is supposed to be bold." has none. The heading mark was on the right line (sent as h5, which looks small and spaced out). The HTML matches the plain text. `InlineHtml` works per line, so export can't move marks between lines.
- Ruled out: proofreading (3 live runs of the whole email kept every mark, and every run changed "gmail" to "Gmail", which the sent email doesn't have, so it wasn't proofread); export; typing, selecting and Control+B with real keys (the NVDA braille log showed `**This is supposed to be bold.**` on the right line and the box matched); six ways of selecting a line. Only selecting from the end of a line with Shift+Down puts the marks one line low, but then braille shows the wrong line, and the user says braille showed the right one.
- The user believes it's how the marks are interpreted; explain gently with the plain-copy evidence if it comes up, and don't keep asking about the box. Don't claim a cause.
- Plan: the user writes a short test (heading, bold line, italic line), checks it in braille and doesn't send. Claude reads the open compose box's text through UI Automation (read only, from the user's own running app; find the window by exact title, never AppActivate by title) and compares line by line with what the user reads. If they match, the user sends it to their dad and Claude reads the sent copy from Sent. To read Sent: a temporary test using `AccountStore.Load()` + `GmailAccount` (reflection to `GetServiceAsync`), passing env vars with `-- RunConfiguration.EnvironmentVariables.X=1`; it uses the package-folder copy of the tokens, which work. Delete it after, and don't print the user's mail beyond what's needed. Mind the per-minute quota: two full loads in a row hit it on 2026-12-09.

## Open questions for the user
- How the plain-text body feels with the Q40: routing in the real compose window, bullets, headings. Claude tested typing, lists and headings with NVDA's log, but couldn't press routing keys.
- Bold and italic: built 2026-12-09 at the user's request (see "Compose body"). Ask how the marks feel in braille.
- Verified 2026-12-08: the user sent a formatted test email from the plain-body build, and the headings and lists came out right for the recipient.
- Not yet verified: whether the Medical and IHS inboxes match Gmail's Primary tab.
- Once, with the app closed, Control+Alt+Shift+G didn't start it. The shortcut, its key and the exe were all fine. Cause unknown (Windows sometimes drops shortcut keys). Ask whether it happens again.
- Settings may be back at their defaults (see "Where the app's data lives"). Offer to restore them if anything in Settings sounds reset.

## User preferences
- Show exactly Gmail's Primary tab: query `in:inbox category:primary`. Never add Promotions or Social. Excluding category labels instead hides real Primary mail. The whole inbox is an opt-in checkbox per account.
- List items put the date and recipients last, after the message (asked 2026-12-09): inbox "Jane Doe, Subject, 2 attachments, 4 messages. Message. Today 10:14 PM"; in a conversation "Jane Doe, 2 attachments. Message. Today 10:14 PM, to me". `Text/ItemText.cs`.
- Attachments save straight to the regular Downloads folder.
- Sent mail with no reply shows in the inbox as a reminder (`AwaitingReply` in code). Since 2026-12-09 it reads "Sent to: Dr. Patel, Appointment, 1 attachment. Message. Mar 4, 2025", with no "Awaiting reply" label, by the user's request.
- Compose headings are Ctrl+Alt+1 to 5, with Ctrl+Alt+0 for normal text. Lists are Ctrl+Shift+8 and 7. Bold and italic are Ctrl+B and Ctrl+I (marks, since 2026-12-09). No underline.
- Braille stability comes first, then bullets showing while typing, then headings labelled. The user would rather have plain text than an unstable box.
- Push to GitHub after each round of changes, using git, never Claude in Chrome.
- Test thoroughly before handing over. The user tests with NVDA and the Q40.

## Proofreading (Control+P in compose)
- Sends the whole body, plus the subject for new messages only (`draft.ThreadId is null`), to Claude and applies the fixes with no review step. Only a spoken result: "Proofreading", then "Fixed 3 mistakes" or "No mistakes found".
- Runs on the user's Claude subscription through Claude Code's print mode (`Proofread/ClaudeCode.cs`), by the user's choice over an API key. Model `opus`, effort `low`, no tools, an empty temp working folder, `--json-schema` for the answer. It uses `%USERPROFILE%\.local\bin\claude.exe` if present (not installed now), else the newest copy the Claude desktop app keeps under `%LOCALAPPDATA%\Claude-Data\*\claude-code`.
- Claude Code was signed in on 2026-12-07 (credentials in `%USERPROFILE%\.claude`). A proofread takes about 2 to 5 seconds.
- Unlike the user's separate Proofreader app (novels, local model only), privacy isn't a concern here: emails may go to Claude. Accuracy matters more: fix real mistakes using the context, but leave slang, casual wording and run-ons alone (`Proofread/ProofreadPrompt.cs`).
- Fixes are worked out word by word (`TextDiff`) and applied by `PlainTextEditor.ApplyChanges`, which pastes over just the stretch from the first change to the last, so one Control+Z undoes them all and the caret stays put. The prompt tells Claude to leave the line marks alone. The subject uses `TextBox.Paste` so its own Control+Z works. Answers that change the line count or too many words are refused, and nothing changes if the message was edited while Claude worked.
- Tests: `ProofreadTests.cs`. `LiveProofreadFixesASloppyEmail` calls the real Claude only when `GMAILREADER_LIVE_PROOFREAD=1` is set.
- If Claude Code ever needs signing in again: run `claude.exe auth login` in a Terminal tab. It opens Chrome. Have the user sign in with the email box, not "Continue with Google": Google's account box can't be reached from the keyboard, and clicking it crashed Chrome twice. The user's keyboard stays in the Claude app when Chrome opens; Windows+6 (Chrome's taskbar spot at the time) got them into Chrome.

## Where the app's data lives (Claude app sandbox trap)
- Data is in the real `%APPDATA%\GmailReader`: accounts.json, client_secret.json (never commit it), DPAPI-encrypted tokens, contacts.bin, dismissed.json, settings.json.
- Programs Claude starts, from the PowerShell tool or a Terminal tab, even with Start-Process, run inside the Claude app's package. Their `%APPDATA%` reads and writes go to `%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming`, and the sandbox's own view of `%APPDATA%\GmailReader` shows that copy, not the real one.
- Until 2026-12-07 Gmail Reader had only ever been started that way, so all its data lived in the package folder. When the user started it from the desktop shortcut it found no accounts. The data was copied to the real folder without overwriting anything. The old copy is still in the package folder, including its older settings.json, which wasn't copied because a fresh one already existed.
- **Rule: never start the real app (without `--sample`) directly** with Start-Process, `&`, or a command in a Terminal tab. Start it through Explorer instead: `explorer.exe <path to exe>`. A copy started directly has two bad effects:
  - Anything done in it (linking accounts, sign-in tokens, contacts, settings) is saved to the package folder, where the user's own copy can't see it. This is the main thing that went wrong: the accounts were linked in copies earlier sessions started, so the data never reached the real folder, and even a correctly started copy showed "No Gmail accounts linked" until the data was copied over.
  - It can't see the real folder, and it holds the single-instance lock, so the user's own shortcut brings that copy forward instead of starting a proper one.
- To read or change the real `%APPDATA%`, put the commands in a .cmd file, run `explorer.exe <file>.cmd`, and have it write its output to a file under `C:\Users\Sarah\Projects`. Delete those files afterwards.
- `--sample` copies are safe to start directly: they use made-up data and save nothing.

## Build, test, push
- The .NET 8 SDK is per-user at `%LOCALAPPDATA%\Microsoft\dotnet`.
- The user usually has the app open, which locks bin\Debug. Build and test elsewhere:
  `dotnet test tests\GmailReader.Tests --artifacts-path $env:TEMP\gmailreader-dev`
  Ask before closing the app to install a build to the normal location, then restart it through Explorer.
- Git and gh are installed but not on PATH. Run this first:
  `$env:PATH = "$env:LOCALAPPDATA\Programs\MinGit\cmd;$env:LOCALAPPDATA\Programs\GitHubCLI\bin;$env:PATH"`
  gh is logged in as smdaniels424-web. Write commit messages to a file inside `.git\` and use `git commit -F`.
- Repo: github.com/smdaniels424-web/gmail-reader (public). index.html and privacy.html at the root are the Google sign-in homepage and privacy policy, served by GitHub Pages. Don't remove them.

## Google and Gmail API
- Cloud project gmail-reader-517015, "In production" but unverified.
- Quota is only 6,000 units per minute per user. Avoid restarting the app back-to-back, and don't add bulk fetches. The thread cache, backoff and one-minute retry exist because of this.

## Code pointers
- Inbox query: `Gmail/GmailAccount.cs` (`PrimaryInboxQuery`, `InboxQuery`).
- Inbox order (fixed 2026-12-10): `LoadThreadsAsync` takes the order from `messages.list` (sorted by each message's date, like Gmail's inbox), not `threads.list`, which sorts a conversation by its first message: a Medical conversation from Nov 11 with replies on Dec 9 was 93rd there and never showed in the first 50. `threads.list` is still called once on the first page, only for change counters (historyId) so unchanged conversations come from memory. A page of 50 messages gives about 40 conversations.
- Lists and hotkeys: `MainForm.cs`. Message detail: `MessageForm.cs`. Compose: `Compose/`. Proofreading: `Proofread/`.
- Body editor: `Compose/PlainTextEditor.cs`. Read "Compose body" below before changing it.
- Open-from-anywhere key: only the desktop shortcut's key now (`DesktopShortcut.cs`; `AppHotkey.cs` describes and checks it, default Control+Alt+Shift+G, set in Settings). The app no longer registers its own Windows hotkey: the user asked on 2026-12-09 to drop it. When the app is running, the shortcut starts a second copy, which asks the open one to come forward (`Program.cs`, `MainForm.WndProc`). Sample mode skips the single-instance check.
- Home screen (2026-12-09, the user's request): Escape, Backspace or U in an inbox goes to `homeList` in `MainForm.cs` (`ShowHome`, `atHome`): each account's inbox with its unread count, then Settings; Enter goes to the item. The app still opens on the first inbox. The home list has only Enter, so mail letter keys can't act on a hidden inbox.
- I (2026-12-09): moves the selected conversation back to the inbox (untrash, remove SPAM) and unmutes it, mainly for search results (`MainForm.MoveToInbox`, `GmailAccount.MoveToInboxAsync`). Muted is read from the `MUTED` label, which Google's API docs don't list: if Gmail refuses it, the conversation still goes to the inbox and the app says it couldn't unmute. **Not yet verified on a real muted conversation.** Muted conversations show "Muted." in lists.
- Shift+E (2026-12-09): archives every inbox conversation that's loaded from the selected sender, with one `messages.batchModify` request (`ArchiveAllFromSender`). Sender = selected message's in a conversation, else the latest non-you sender. No confirmation, by the user's no-popups preference.
- P (2026-12-09): saves a PDF to the download folder: the whole conversation from the inbox or search, the selected message in a conversation or the message window (`Printing/MailPdf.cs`, QuestPDF under its free Community license). Thread PDFs leave out quoted earlier messages. Segoe UI is loaded straight from the Fonts folder (QuestPDF couldn't find it otherwise); "Heading 2: " lines print as headings. The text is real text, readable by screen readers.
- L (2026-12-09): in a conversation or the message window, lists the message's links (`LinksForm.cs`); Enter opens one with the default browser or mail app and closes the list, Escape closes it; no links → "No links in this message." Links are collected when a message is parsed (`Text/LinkFinder.cs`: `<a href>` from HTML, or web addresses typed in plain text; http, https and mailto only; each address once). Items read "words, site" so a link can't hide where it goes.
- Settings (2026-12-09): opens on a list of sections; Enter opens one (a GroupBox page, so NVDA says its name), Escape goes back, Escape on the list closes. "Hot keys" in the list opens the key list. `SettingsForm.cs`. Settings can't open in `--sample` mode; `SettingsFormTests` drives it.
- Hot key list: `KeyList.cs` (the data, in groups) and `KeysForm.cs` (two lists, Enter opens a group, Escape/Backspace back, Escape closes). Opened with F1 or Settings' "Show all hot keys" button. **Update `KeyList.cs` and README.md whenever a key is added or changed.** `tools\keys.ps1` drives it with NVDA's log.
- Gmail's "slow down" answers: `Gmail/SlowDown.cs`. Inbox checks wait a minute and retry quietly; Send waits a minute and retries, up to 3 tries, saying so, and Escape stops the wait.
- List item text: `Text/ItemText.cs`. HTML to readable text: `Text/HtmlToText.cs`.

## Checking the app yourself
- Run with `--sample` for fake data without signing in. Compose opens in sample mode but refuses to send.
- Read the running app's list items and fields through UI Automation from PowerShell.
- NVDA's log shows what was spoken and brailled: restart NVDA with `nvda.exe -r --log-level=12 -f %TEMP%\nvdaio.log`, drive the app, read the log, then restart NVDA with plain `nvda.exe -r` and delete the log. Use a short log path; one under the long Claude scratchpad folder doesn't work.
- `tools\drive.ps1 -Exe <GmailReader.exe> -Log %TEMP%\nvdaio.log` types into the compose body of a `--sample` copy and prints what NVDA spoke and brailled. `tools\measure.ps1 -Exe <GmailReader.exe>` prints each compose field's on-screen bounds. Run them on a test build (the `--artifacts-path` output), not the user's open copy. PowerShell 5.1 can't run scripts from very long paths; copy them to a short folder if needed.
- Never bring a window forward with `AppActivate("some title")`: it matches by prefix, and on 2026-12-09 `AppActivate("Settings - Gmail Reader")` brought up Windows' own Settings app, which got the test keys (only navigation, nothing changed). Find the window by its exact title with EnumWindows, and check before every key that the foreground window belongs to that process. To check Settings with NVDA: `dotnet test ... --filter ShowForScreenReaderCheck -- RunConfiguration.EnvironmentVariables.GMAILREADER_SHOW_SETTINGS=1` shows it for 40 seconds (a plain environment variable doesn't reach the test host, and `Get-Process` doesn't see the test window's title).
- SendKeys only reaches the app when Windows lets it come to the front. On 2026-12-07, with Chrome in front, the keys went to Chrome instead. Check that the app is in front before typing, and stop if it isn't.
- Screen control of Gmail Reader (computer use) was declined by the user on 2026-12-07; ask before trying again.

## Fixed 2026-12-07: the message body was only 100 pixels wide
The compose window's TableLayoutPanel placed controls in the next free cell, and it skips hidden controls (Bcc, suggestions). Subject and the body slid into the narrow label column, so the body wrapped every two or three words. NVDA reads rich edit lines as screen lines, so arrowing and braille gave two-word fragments. This was true of the original box too, and it's very likely the real cause of the WebView2 "each word on its own line" report below. Every compose row now has explicit cells. `ComposeLayoutTests` guards this. Claude checked the fix with NVDA's log: full lines are spoken and shown in braille.

## Compose body: plain TextBox with line marks (2026-12-08)
- Why: braille cursor routing. On 2026-12-08 the user compared a RichTextBox and a plain TextBox side by side with the Q40. The NVDA log showed most routing presses in the RichTextBox did nothing, and every one in the TextBox moved the caret. From NVDA's source: for a plain Edit box NVDA converts the braille cell to an offset by arithmetic and sends EM_SETSEL. For rich edit it goes through TOM across processes and finds the spot by a binary search with text comparisons (generic `moveToCodepointOffset`), then sets the TOM selection without scrolling. Don't go back to a rich edit or web editor for the body.
- Formatting is visible text at the start of a line: `# ` to `##### ` headings, `• `/`- `/`* ` bullets, `1. `/`1) ` numbers. `Export` turns them into `<hN>`, `<ul>`, `<ol start>`. Ctrl+Shift+8/7 and Ctrl+Alt+0 to 5 just add, swap or remove the mark through `Paste`, so Control+Z works. Enter in a list item adds the next mark; Enter on an empty item removes it ("List ended").
- WinForms TextBox quirks handled: it selects all text on first focus unless a caret position was set (constructor and `Text` setter call `Select(0, 0)`). Ctrl+Backspace would type a box character (handled as delete word). Pasted bare "\n" line breaks are converted to "\r\n". `SelectedText` clears undo; `Paste(string)` doesn't. MaxLength is raised from 32767.
- NVDA speaks "#" by its symbol name, so a heading line sounds like "number number Plan". Braille shows "## Plan", which is the point.
- Bold and italic (2026-12-09): marks around words, `**bold**`, `_italic_` or `*italic*` (`InlineHtml`, turned into `<b>`/`<i>` on export; the plain-text part keeps the marks). A mark counts only when it touches a word inside and has a space, punctuation or line edge outside, so "5*3" and "my_report_final" stay plain, and a "* " bullet isn't italic. Control+B / Control+I wrap the word at the caret or the selection, or unwrap it, looking past the other mark so bold italic `**_word_**` toggles either one. The keys use `_` for italic so it can't be confused with `**`. With no word at the caret they type the pair with the caret between ("Bold, type the words"). They say the words they changed ("Bold: This is supposed to be bold."), and a selection of only line breaks changes nothing ("No words selected…"). See "Open: bold and italic one line low" for why. No underline: email has no standard mark, and it looks like a link. The proofread prompt leaves the marks alone.
- NVDA 2027.2 (merged to master on 2026-11-17, nvaccess/nvda#21002) will report TOM heading styles and lists in rich edit boxes. That doesn't fix rich edit routing, so it's no reason to switch back.
- `tools\drive.ps1` now also types a heading and a list. Results on 2026-12-08: "Heading 2" then braille "## Plan"; bullets "• Milk", "• Eggs"; "List ended"; Ctrl+Backspace spoke the deleted word.

## History: headings and lists in the old RichTextBox body
The user's complaint with the RichTextBox body: NVDA doesn't read headings or bullets back the way Word does, or reads them in the wrong spot. Bullets don't show after "Bulleted list" is announced. After adding a heading, only about 10 of the Q40's 40 braille cells are used, so there's a lot of panning. The emails that arrive are formatted correctly. The problem is only what the user hears and feels while typing.
- Cause: NVDA 2026.2's rich edit support (TOM) reports only font name, size, bold and so on, never heading levels or lists (2027.2 adds them, see above). Rich edit bullets are drawn, not part of the text, so NVDA can't show them. The short braille line after a heading is most likely the large heading font together with NVDA's rich edit line handling. This wasn't confirmed.
- Tried and rolled back (commits fd47a2d, d7ccf47; the code is still in history): an Edge WebView2 editor (`HtmlEditor.cs` and `editor.html`).
  - First version: a contenteditable div inside a page. NVDA went into browse mode, braille showed "message body edt", Enter behaved badly, and "end" (end of the edit field) appeared after the text.
  - Second version: the whole page in designMode, so NVDA stays in focus mode. The user then reported that each word seemed to sit on its own line and needed arrowing to review. The DOM was fine: typing real keys "Hello there my friend" gave a single `<div>Hello there my friend</div>`. So the split is in how NVDA or Chromium's accessibility reports lines for a designMode document, most likely NVDA's compound text treating pieces as separate lines. This wasn't diagnosed further.
  - The user asked for the original text box back. Don't retry WebView2 without a clear plan, and have the user test a small prototype before replacing the editor again.
- The RichTextBox was then replaced by the plain TextBox (see "Compose body"), mainly because braille routing failed in it.
- The user wants to stay in focus mode always, with a plain box like Word. No browse mode.
