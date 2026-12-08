using System.Text;

namespace GmailReader.Proofread;

/// <summary>One place where the corrected text differs: replace Length characters at Start with Replacement.</summary>
public sealed record TextChange(int Start, int Length, string Replacement);

/// <summary>
/// Compares the original and corrected text word by word, so only the words that changed are replaced
/// and the formatting of everything else is kept.
/// </summary>
public static class TextDiff
{
    /// <summary>Changes in order from the start of the text. Apply them from the last to the first.</summary>
    public static List<TextChange> Changes(string original, string corrected)
    {
        var a = Tokens(original);
        var b = Tokens(corrected);

        // Skip the parts at the start and end that are the same, which is nearly everything.
        int prefix = 0;
        while (prefix < a.Count && prefix < b.Count && a[prefix].Text == b[prefix].Text) prefix++;
        int suffix = 0;
        while (suffix < a.Count - prefix && suffix < b.Count - prefix && a[^(suffix + 1)].Text == b[^(suffix + 1)].Text) suffix++;

        int n = a.Count - prefix - suffix, m = b.Count - prefix - suffix;
        // Longest common subsequence of the middle tokens.
        var lcs = new int[n + 1, m + 1];
        for (int i = n - 1; i >= 0; i--)
            for (int j = m - 1; j >= 0; j--)
                lcs[i, j] = a[prefix + i].Text == b[prefix + j].Text ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        var changes = new List<TextChange>();
        int x = 0, y = 0;
        int? hunkStart = null;
        var replacement = new StringBuilder();

        int Pos(int i) => prefix + i < a.Count ? a[prefix + i].Start : original.Length;
        void Close()
        {
            if (hunkStart is null) return;
            changes.Add(new TextChange(Pos(hunkStart.Value), Pos(x) - Pos(hunkStart.Value), replacement.ToString()));
            hunkStart = null;
            replacement.Clear();
        }

        while (x < n || y < m)
        {
            if (x < n && y < m && a[prefix + x].Text == b[prefix + y].Text)
            {
                Close();
                x++; y++;
            }
            else if (y < m && (x == n || lcs[x, y + 1] >= lcs[x + 1, y]))
            {
                hunkStart ??= x;
                replacement.Append(b[prefix + y].Text);
                y++;
            }
            else
            {
                hunkStart ??= x;
                x++;
            }
        }
        Close();
        return changes;
    }

    /// <summary>How many words were changed, for a sanity check on Claude's answer.</summary>
    public static int WordsTouched(string original, IEnumerable<TextChange> changes) =>
        changes.Sum(c => Math.Max(1, Tokens(original.Substring(c.Start, c.Length)).Count(t => char.IsLetterOrDigit(t.Text[0]))));

    public static int WordCount(string text) => Tokens(text).Count(t => char.IsLetterOrDigit(t.Text[0]));

    public static string Apply(string text, IEnumerable<TextChange> changes)
    {
        var sb = new StringBuilder(text);
        foreach (var c in changes.OrderByDescending(c => c.Start))
            sb.Remove(c.Start, c.Length).Insert(c.Start, c.Replacement);
        return sb.ToString();
    }

    readonly record struct Token(int Start, string Text);

    /// <summary>Words (letters, digits and apostrophes inside words), runs of spaces, and single other characters.</summary>
    static List<Token> Tokens(string text)
    {
        var tokens = new List<Token>();
        int i = 0;
        while (i < text.Length)
        {
            int start = i;
            char c = text[i];
            if (char.IsLetterOrDigit(c))
            {
                while (i < text.Length && (char.IsLetterOrDigit(text[i])
                    || (text[i] is '\'' or '’' && i + 1 < text.Length && char.IsLetter(text[i + 1]))))
                    i++;
            }
            else if (c is ' ' or '\t')
            {
                while (i < text.Length && text[i] is ' ' or '\t') i++;
            }
            else i++;
            tokens.Add(new Token(start, text[start..i]));
        }
        return tokens;
    }
}
