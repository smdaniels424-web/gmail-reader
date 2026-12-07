using System.Text;

namespace GmailReader.Text;

/// <summary>Builds the single line of text NVDA speaks and brailles for each list item.</summary>
public static class ItemText
{
    public static string ForThread(MailThread thread, Person me)
    {
        var latest = thread.Latest;
        var sb = new StringBuilder();
        if (thread.Unread) sb.Append("Unread. ");
        if (thread.AwaitingReply) sb.Append("Awaiting reply. ");
        if (thread.Starred) sb.Append("Starred. ");
        if (thread.AwaitingReply) sb.Append("To ").Append(ShortRecipients(latest, me));
        else sb.Append(NameOf(latest.From, me));
        sb.Append(", ")
          .Append(When(latest.Date)).Append(", ")
          .Append(SubjectOrPlaceholder(thread.Subject));
        if (thread.AttachmentCount > 0) sb.Append(", ").Append(Count(thread.AttachmentCount, "attachment"));
        if (thread.Messages.Count > 1) sb.Append(", ").Append(Count(thread.Messages.Count, "message"));
        sb.Append(". ").Append(Preview(latest.Body));
        return sb.ToString();
    }

    static string Preview(string body) =>
        BodyFormatter.OneLine(AppSettings.Current.HideQuotedText ? BodyFormatter.StripQuoted(body) : body);

    public static string ForMessage(EmailMessage message, Person me)
    {
        var sb = new StringBuilder();
        sb.Append(NameOf(message.From, me)).Append(", ")
          .Append(When(message.Date)).Append(", to ")
          .Append(ShortRecipients(message, me));
        if (message.Attachments.Count > 0) sb.Append(", ").Append(Count(message.Attachments.Count, "attachment"));
        sb.Append(". ").Append(Preview(message.Body));
        return sb.ToString();
    }

    public static string SubjectOrPlaceholder(string subject) =>
        string.IsNullOrWhiteSpace(subject) ? "(no subject)" : subject;

    public static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";

    public static string When(DateTime date)
    {
        var today = DateTime.Today;
        if (date.Date == today) return "Today " + date.ToString("h:mm tt");
        if (date.Date == today.AddDays(-1)) return "Yesterday " + date.ToString("h:mm tt");
        if (date.Year == today.Year) return date.ToString("MMM d, h:mm tt");
        return date.ToString("MMM d, yyyy");
    }

    static string NameOf(Person p, Person me) =>
        string.Equals(p.Email, me.Email, StringComparison.OrdinalIgnoreCase) ? "me" : p.Name;

    static string ShortRecipients(EmailMessage message, Person me)
    {
        var names = message.To.Concat(message.Cc).Select(p => NameOf(p, me)).ToList();
        if (names.Count <= 3) return string.Join(", ", names);
        return $"{string.Join(", ", names.Take(2))} and {names.Count - 2} others";
    }
}
