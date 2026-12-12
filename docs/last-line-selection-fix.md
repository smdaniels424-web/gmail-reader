# Fix: Home, then Shift+Down doesn't select the last line

Written 2026-12-11 so the same fix can be made in Sarah's other apps (DiscordReader, NovelWriter, Proofreader,
SymptomTracker, or any new one). Fixed in Gmail Reader's message body in commit 6e9ee04.

## What the user notices
In a multi-line text box, on the **last** line, Home then Shift+Down Arrow selects nothing, so NVDA says nothing
and Control+B, Delete or Copy has nothing to work on. Her workaround was typing an extra blank line at the end.
Word selects to the end of the line instead, which is what she expects.

## Why
A plain Windows text box (Win32 Edit, which WinForms `TextBox` and `RichTextBox` wrap) moves Shift+Down to the
"same spot on the next line". The last line has no next line, so the key does nothing. Shift+End does work there
(NVDA says "Last line. selected"), so it's only Shift+Down. The same is true of Shift+Up on the **first** line.

## The fix (as in Word)
- Shift+Down when the selection's end is on the last line (and not already at the end of the text): select from
  the selection's start to the end of the text.
- Shift+Up when the selection's start is on the first line (and not already at 0): select from the selection's end
  to the start of the text.
- Keep the caret at the moving end, so a following Shift+Up/Shift+Down shrinks the selection from the right side.
  In Win32 that's `EM_SETSEL(anchor, caret)`: the caret goes to the second number. (`TextBox.Select(start, length)`
  always puts the caret at the end, which is wrong for Shift+Up.)
- Use the control's own line numbers (`GetLineFromCharIndex`), not "\n" counting, so word-wrapped lines work:
  the check is "is this the last *screen* line".
- Handle the key in `OnKeyDown` and set `e.Handled = e.SuppressKeyPress = true` only when the fix applies;
  otherwise leave the key to the box.

WinForms code from Gmail Reader (`src/GmailReader/Compose/PlainTextEditor.cs`, in a `TextBox` subclass):

```csharp
protected override void OnKeyDown(KeyEventArgs e)
{
    if ((e.KeyData == (Keys.Shift | Keys.Down) && SelectToEdge(down: true))
        || (e.KeyData == (Keys.Shift | Keys.Up) && SelectToEdge(down: false)))
    {
        e.Handled = e.SuppressKeyPress = true;
        return;
    }
    base.OnKeyDown(e);
}

bool SelectToEdge(bool down)
{
    int start = SelectionStart, end = start + SelectionLength;
    if (down ? GetLineFromCharIndex(end) != GetLineFromCharIndex(TextLength) || end == TextLength
             : GetLineFromCharIndex(start) != 0 || start == 0)
        return false;
    SendMessage(Handle, EM_SETSEL, down ? start : end, down ? TextLength : 0);
    ScrollToCaret();
    return true;
}

const int EM_SETSEL = 0xB1;

[System.Runtime.InteropServices.DllImport("user32.dll")]
static extern IntPtr SendMessage(IntPtr hWnd, int msg, nint wParam, nint lParam);
```

If an app has several multi-line boxes, put this in one small `TextBox` subclass and use it for all of them.
For other kinds of boxes (WPF, a web page, Qt and so on), first check with real keys whether the problem exists
there at all before changing anything; the idea is the same, the code isn't.

## Checking it
- A unit test in Gmail Reader: `ShiftDownOnTheLastLineSelectsToTheEndAndShiftUpOnTheFirstToTheStart` in
  `tests/GmailReader.Tests/PlainTextEditorTests.cs`.
- Real keys plus NVDA's log: `tools/lastline.ps1` starts a `--sample` copy, types three lines, tries Home+Shift+End,
  Home+Shift+Down, Shift+Up past the first line and Shift+Down past the last, and prints what got selected
  (read with `EM_GETSEL` on the focused box) and what NVDA spoke and brailled. Adapt the start-up keys for another
  app. It stops if the app isn't in front, so keys never go to another program. Expected after the fix: Home,
  Shift+Down on the last line → NVDA says "Last line. selected".
- See Gmail Reader's CLAUDE.md, "Checking the app yourself", for restarting NVDA with a log.
