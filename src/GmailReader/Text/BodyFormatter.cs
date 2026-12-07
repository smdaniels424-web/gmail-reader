using System.Text.RegularExpressions;

namespace GmailReader.Text;

public static partial class BodyFormatter
{
    // Gmail sometimes wraps "On <date> <name> <email> wrote:" across two lines.
    [GeneratedRegex(@"^On\s.+wrote:$")]
    private static partial Regex OnWrote();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    // Zero-width and filler characters marketing emails use to pad their preview text.
    [GeneratedRegex(@"[\u00AD\u034F\u180E\u200B-\u200F\u2028\u2029\u202A-\u202E\u2060-\u2064\uFEFF]")]
    private static partial Regex Invisible();

    [GeneratedRegex(@"[ \t]+(?=\n)|(?<=\n)[ \t]+")]
    private static partial Regex SpacesAroundLineBreaks();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExtraBlankLines();

    /// <summary>Removes invisible padding characters, so screen readers and braille don't have to wade through them.</summary>
    public static string RemoveInvisible(string text)
    {
        var cleaned = Invisible().Replace(text.Replace("\r\n", "\n"), "");
        cleaned = SpacesAroundLineBreaks().Replace(cleaned, "");
        return ExtraBlankLines().Replace(cleaned, "\n\n").Trim();
    }

    /// <summary>Removes quoted reply history and the signature so only the new text is left.</summary>
    public static string StripQuoted(string body)
    {
        var lines = body.Replace("\r\n", "\n").Split('\n');
        var kept = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line == "--") break;
            if (line.StartsWith("-----Original Message", StringComparison.OrdinalIgnoreCase)) break;
            if (OnWrote().IsMatch(line)) break;
            if (line.StartsWith("On ") && i + 1 < lines.Length && OnWrote().IsMatch(line + " " + lines[i + 1].Trim())) break;
            if (line.StartsWith('>')) continue;
            kept.Add(lines[i]);
        }
        return string.Join("\n", kept).Trim();
    }

    /// <summary>Collapses all line breaks and runs of spaces so text fits in one list item.</summary>
    public static string OneLine(string text) => Whitespace().Replace(text, " ").Trim();
}
