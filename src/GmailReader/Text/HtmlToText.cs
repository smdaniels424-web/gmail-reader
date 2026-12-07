using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using HtmlDocument = HtmlAgilityPack.HtmlDocument;

namespace GmailReader.Text;

/// <summary>
/// Turns an HTML email into plain text with sensible line breaks, for reading line by line.
/// Headings get a "Heading 2:" label and list items a bullet or number, so that structure isn't lost.
/// </summary>
public static partial class HtmlToText
{
    static readonly HashSet<string> Skipped = new() { "head", "script", "style", "title" };
    static readonly HashSet<string> Blocks = new()
    {
        "p", "div", "table", "tr", "ul", "ol", "blockquote", "pre", "section", "article", "header", "footer", "hr",
    };

    [GeneratedRegex(@"[ \t\r\n ]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex ExtraBlankLines();

    [GeneratedRegex(@"<(h[1-6]|ul|ol)[\s>]", RegexOptions.IgnoreCase)]
    private static partial Regex StructureTags();

    /// <summary>True when the HTML has headings or lists, which a plain-text version would lose.</summary>
    public static bool HasStructure(string html) => StructureTags().IsMatch(html);

    public static string Convert(string html)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        var sb = new StringBuilder();
        Walk(doc.DocumentNode, sb);

        var lines = sb.ToString().Split('\n').Select(l => l.Trim());
        return ExtraBlankLines().Replace(string.Join("\n", lines), "\n\n").Trim();
    }

    static void Walk(HtmlNode node, StringBuilder sb)
    {
        switch (node.NodeType)
        {
            case HtmlNodeType.Text:
                sb.Append(Spaces().Replace(HtmlEntity.DeEntitize(node.InnerText), " "));
                return;
            case HtmlNodeType.Comment:
                return;
        }

        var name = node.Name.ToLowerInvariant();
        if (Skipped.Contains(name)) return;

        switch (name)
        {
            case "br":
                sb.Append('\n');
                return;
            case "img":
                var alt = node.GetAttributeValue("alt", "");
                if (alt.Trim().Length > 0) sb.Append(alt.Trim());
                return;
            case "h1" or "h2" or "h3" or "h4" or "h5" or "h6":
                sb.Append($"\nHeading {name[1]}: ");
                WalkChildren(node, sb);
                sb.Append('\n');
                return;
            case "li":
                var list = node.ParentNode;
                if (list?.Name.Equals("ol", StringComparison.OrdinalIgnoreCase) == true)
                    sb.Append($"\n{list.ChildNodes.Where(c => c.Name.Equals("li", StringComparison.OrdinalIgnoreCase)).ToList().IndexOf(node) + 1}. ");
                else
                    sb.Append("\n• ");
                WalkChildren(node, sb);
                return;
            case "td" or "th":
                sb.Append(' ');
                break;
        }

        bool block = Blocks.Contains(name);
        if (block) sb.Append('\n');
        WalkChildren(node, sb);
        if (block) sb.Append('\n');
    }

    static void WalkChildren(HtmlNode node, StringBuilder sb)
    {
        foreach (var child in node.ChildNodes) Walk(child, sb);
    }
}
