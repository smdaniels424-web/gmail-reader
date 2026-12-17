using System.Text;
using GmailReader.Text;
using MimeKit;
using Message = Google.Apis.Gmail.v1.Data.Message;
using MessagePart = Google.Apis.Gmail.v1.Data.MessagePart;

namespace GmailReader.Gmail;

/// <summary>Turns Gmail API threads into the app's own simple models.</summary>
public static class GmailParser
{
    public static MailThread? ToThread(Google.Apis.Gmail.v1.Data.Thread thread)
    {
        var messages = thread.Messages?.ToList();
        if (messages is null || messages.Count == 0) return null;

        // Leave out messages that were individually deleted, unless that's all there is.
        var visible = messages.Where(m => !HasLabel(m, "TRASH")).ToList();
        bool inTrash = visible.Count == 0;
        if (!inTrash) messages = visible;

        return new MailThread
        {
            Id = thread.Id,
            Subject = Header(messages[0], "Subject"),
            Messages = messages.Select(ToMessage).ToList(),
            Unread = messages.Any(m => HasLabel(m, "UNREAD")),
            Starred = messages.Any(m => HasLabel(m, "STARRED")),
            InInbox = thread.Messages.Any(m => HasLabel(m, "INBOX")),
            Muted = thread.Messages.Any(m => HasLabel(m, GmailAccount.MutedLabel)),
            InTrash = inTrash,
            InSpam = messages.Any(m => HasLabel(m, "SPAM")),
        };
    }

    static EmailMessage ToMessage(Message message)
    {
        string? plain = null, html = null;
        var attachments = new List<AttachmentInfo>();
        Walk(message.Payload, ref plain, ref html, attachments);

        // Plain text reads best, unless the HTML has headings or lists that the plain version drops.
        var body = html is not null && (plain is null || HtmlToText.HasStructure(html))
            ? HtmlToText.Convert(html)
            : plain ?? message.Snippet ?? "";
        var date = message.InternalDate is long ms
            ? DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime
            : DateTime.Now;

        return new EmailMessage
        {
            Id = message.Id,
            InInbox = HasLabel(message, "INBOX"),
            From = ParseAddresses(Header(message, "From")).FirstOrDefault() ?? new Person("(unknown sender)", ""),
            To = ParseAddresses(Header(message, "To")),
            Cc = ParseAddresses(Header(message, "Cc")),
            Date = date,
            Body = BodyFormatter.RemoveInvisible(body),
            Attachments = attachments,
            Links = LinkFinder.Find(html, plain),
            MessageIdHeader = Header(message, "Message-ID"),
            References = Header(message, "References"),
        };
    }

    static void Walk(MessagePart? part, ref string? plain, ref string? html, List<AttachmentInfo> attachments)
    {
        if (part is null) return;

        if (!string.IsNullOrEmpty(part.Filename))
        {
            // Images embedded in the body (logos, signatures) aren't real attachments.
            bool embedded = PartHeader(part, "Content-Disposition").StartsWith("inline", StringComparison.OrdinalIgnoreCase)
                            && PartHeader(part, "Content-ID") != "";
            if (!embedded) attachments.Add(new AttachmentInfo(part.Filename, part.Body?.AttachmentId, part.Body?.Data));
            return;
        }

        if (part.Body?.Data is { } data)
        {
            if (part.MimeType == "text/plain") plain ??= Encoding.UTF8.GetString(Base64Url.Decode(data));
            else if (part.MimeType == "text/html") html ??= Encoding.UTF8.GetString(Base64Url.Decode(data));
        }

        if (part.Parts is null) return;
        foreach (var child in part.Parts) Walk(child, ref plain, ref html, attachments);
    }

    public static List<Person> ParseAddresses(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !InternetAddressList.TryParse(value, out var list)) return new();
        return list.Mailboxes
            .Select(m => new Person(string.IsNullOrWhiteSpace(m.Name) ? m.Address : m.Name, m.Address))
            .ToList();
    }

    static bool HasLabel(Message m, string label) => m.LabelIds?.Contains(label) == true;

    static string Header(Message m, string name) =>
        m.Payload?.Headers?.FirstOrDefault(h => h.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value ?? "";

    static string PartHeader(MessagePart p, string name) =>
        p.Headers?.FirstOrDefault(h => h.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value ?? "";
}
