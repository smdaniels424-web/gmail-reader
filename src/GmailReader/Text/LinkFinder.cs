using System.Text.RegularExpressions;
using HtmlAgilityPack;
using HtmlDocument = HtmlAgilityPack.HtmlDocument;

namespace GmailReader.Text;

/// <summary>A link in a message: the words it's on (or the address itself) and where it goes.</summary>
public sealed record MailLink(string Text, string Url)
{
    /// <summary>"Track your order, ups.com": the words, then the site, so a link can't hide where it goes.</summary>
    public override string ToString()
    {
        if (Url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            var address = Uri.UnescapeDataString(Url[7..].Split('?')[0]);
            return Text.Equals(address, StringComparison.OrdinalIgnoreCase) ? $"Email {address}" : $"{Text}, email {address}";
        }
        var site = Uri.TryCreate(Url, UriKind.Absolute, out var uri) ? uri.Host.StartsWith("www.") ? uri.Host[4..] : uri.Host : Url;
        // An address typed in the text is its own words ("www." ones get "https://" added to open them).
        return Text == Url || "https://" + Text == Url ? Text : $"{Text}, {site}";
    }
}

/// <summary>Finds the links in an email, from its HTML when it has one, otherwise from addresses typed in the text.</summary>
public static partial class LinkFinder
{
    [GeneratedRegex(@"\b(?:https?://|www\.)[^\s<>""']+", RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    public static List<MailLink> Find(string? html, string? plain) =>
        html is not null ? FromHtml(html) : FromText(plain ?? "");

    public static List<MailLink> FromHtml(string html)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        var links = new List<MailLink>();
        foreach (var a in doc.DocumentNode.SelectNodes("//a[@href]") ?? Enumerable.Empty<HtmlNode>())
        {
            var url = HtmlEntity.DeEntitize(a.GetAttributeValue("href", "")).Trim();
            if (!IsFollowable(url)) continue;
            var text = Spaces().Replace(HtmlEntity.DeEntitize(a.InnerText), " ").Trim();
            if (text.Length == 0) text = a.SelectSingleNode(".//img[@alt]")?.GetAttributeValue("alt", "").Trim() ?? "";
            if (text.Length == 0) text = url;
            links.Add(new MailLink(text, url));
        }
        return Distinct(links);
    }

    public static List<MailLink> FromText(string text) =>
        Distinct(Address().Matches(text)
            .Select(m => m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', ']'))
            .Select(url => new MailLink(url, url.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + url : url))
            .ToList());

    /// <summary>Only web and email links; not page anchors or scripts.</summary>
    static bool IsFollowable(string url) =>
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Each address once, with the words from its first appearance (newsletters repeat links).</summary>
    static List<MailLink> Distinct(List<MailLink> links) =>
        links.GroupBy(l => l.Url, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
}
