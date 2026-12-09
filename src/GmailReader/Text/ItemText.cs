using System.Text;

namespace GmailReader.Text;

/// <summary>
/// Builds the single line of text NVDA speaks and brailles for each list item: who it's from and the subject,
/// then the message, then the date and (for single messages) who it went to. Your own unanswered sent mail
/// starts "Sent to: " and the recipients instead of the sender.
/// </summary>
public static class ItemText
{
    public static string ForThread(MailThread thread, Person me)
    {
        var latest = thread.Latest;
        var sb = new StringBuilder();
        if (thread.Unread) sb.Append("Unread. ");
        if (thread.Starred) sb.Append("Starred. ");
        if (thread.Muted) sb.Append("Muted. ");
        // Your sent message with no reply yet: "Sent to: Dr. Patel, Appointment".
        if (thread.AwaitingReply) sb.Append("Sent to: ").Append(ShortRecipients(latest, me)).Append(", ");
        else sb.Append(NameOf(latest.From, me)).Append(", ");
        sb.Append(SubjectOrPlaceholder(thread.Subject));
        if (thread.AttachmentCount > 0) sb.Append(", ").Append(Count(thread.AttachmentCount, "attachment"));
        if (thread.Messages.Count > 1) sb.Append(", ").Append(Count(thread.Messages.Count, "message"));
        return WithBody(sb, latest.Body, When(latest.Date));
    }

    public static string ForMessage(EmailMessage message, Person me)
    {
        var sb = new StringBuilder();
        sb.Append(NameOf(message.From, me));
        if (message.Attachments.Count > 0) sb.Append(", ").Append(Count(message.Attachments.Count, "attachment"));
        return WithBody(sb, message.Body, $"{When(message.Date)}, to {ShortRecipients(message, me)}");
    }

    /// <summary>Adds the message preview, then <paramref name="end"/>, each as its own sentence.</summary>
    static string WithBody(StringBuilder sb, string body, string end)
    {
        var preview = Preview(body);
        if (preview.Length > 0) Sentence(sb).Append(preview);
        Sentence(sb).Append(end);
        return sb.ToString();
    }

    static StringBuilder Sentence(StringBuilder sb) =>
        sb.Append(sb.Length > 0 && ".?!".Contains(sb[^1]) ? " " : ". ");

    static string Preview(string body) =>
        BodyFormatter.OneLine(AppSettings.Current.HideQuotedText ? BodyFormatter.StripQuoted(body) : body);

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
