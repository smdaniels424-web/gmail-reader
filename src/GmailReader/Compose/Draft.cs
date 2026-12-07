using System.Net;
using System.Text;
using MimeKit;

namespace GmailReader.Compose;

/// <summary>A file to send: either one you picked from disk, or an attachment being forwarded from Gmail.</summary>
public sealed class ComposeAttachment
{
    public required string FileName { get; init; }
    public string? LocalPath { get; init; }
    public Func<CancellationToken, Task<byte[]>>? Fetch { get; init; }

    public Task<byte[]> ReadAsync(CancellationToken ct) =>
        LocalPath is not null ? File.ReadAllBytesAsync(LocalPath, ct) : Fetch!(ct);
}

/// <summary>
/// What the compose window starts with: a new message, a reply, or a forward.
/// The quoted original isn't put in the body you edit; it's added below your text when sending, as Gmail does.
/// </summary>
public sealed class Draft
{
    public required Account From { get; set; }
    public required string Title { get; init; }
    public string To { get; init; } = "";
    public string Cc { get; init; } = "";
    public string Subject { get; init; } = "";
    public List<ComposeAttachment> Attachments { get; } = new();

    /// <summary>For replies and forwards: keeps the message in the same Gmail conversation.</summary>
    public Account? ThreadAccount { get; init; }
    public string? ThreadId { get; init; }
    public string? InReplyTo { get; init; }
    public string? References { get; init; }
    public string QuoteHtml { get; init; } = "";
    public string QuoteText { get; init; } = "";

    public bool IsReply => InReplyTo is not null;

    public static Draft New(Account from) => new() { From = from, Title = "New message" };

    public static Draft Reply(Account account, MailThread thread, EmailMessage original, bool all)
    {
        var me = account.Me.Email;
        bool Mine(Person p) => p.Email.Equals(me, StringComparison.OrdinalIgnoreCase);
        bool fromMe = Mine(original.From);

        List<Person> to, cc;
        if (fromMe)
        {
            // Replying to your own message goes to the people you sent it to.
            to = original.To;
            cc = all ? original.Cc : new();
        }
        else
        {
            to = all ? original.To.Prepend(original.From).Where(p => !Mine(p)).ToList() : new() { original.From };
            cc = all ? original.Cc.Where(p => !Mine(p)).ToList() : new();
        }
        to = Distinct(to);
        cc = Distinct(cc).Where(c => !to.Any(t => t.Email.Equals(c.Email, StringComparison.OrdinalIgnoreCase))).ToList();

        var header = $"On {original.Date:ddd, MMM d, yyyy} at {original.Date:h:mm tt} {original.From.Name} <{original.From.Email}> wrote:";
        var who = to.Count > 0 ? string.Join(", ", to.Select(p => p.Name)) : "yourself";
        return new Draft
        {
            From = account,
            Title = $"{(all ? "Reply all" : "Reply")} to {who}",
            To = Addresses(to),
            Cc = Addresses(cc),
            Subject = Prefixed("Re: ", thread.Subject, "re:"),
            ThreadAccount = account,
            ThreadId = thread.Id,
            InReplyTo = original.MessageIdHeader,
            References = $"{original.References} {original.MessageIdHeader}".Trim(),
            QuoteText = header + "\n" + string.Join("\n", original.Body.Split('\n').Select(l => "> " + l.TrimEnd('\r'))),
            QuoteHtml = "<div class=\"gmail_quote\"><div dir=\"ltr\" class=\"gmail_attr\">" + WebUtility.HtmlEncode(header) +
                        "<br></div><blockquote class=\"gmail_quote\" style=\"margin:0px 0px 0px 0.8ex;border-left:1px solid rgb(204,204,204);padding-left:1ex\">" +
                        ToHtml(original.Body) + "</blockquote></div>",
        };
    }

    public static Draft Forward(Account account, MailThread thread, EmailMessage original)
    {
        var lines = new StringBuilder();
        lines.Append("---------- Forwarded message ---------\n");
        lines.Append($"From: {original.From}\n");
        lines.Append($"Date: {original.Date:ddd, MMM d, yyyy} at {original.Date:h:mm tt}\n");
        lines.Append($"Subject: {thread.Subject}\n");
        lines.Append($"To: {string.Join(", ", original.To)}\n");
        if (original.Cc.Count > 0) lines.Append($"Cc: {string.Join(", ", original.Cc)}\n");
        var header = lines.ToString();

        var draft = new Draft
        {
            From = account,
            Title = $"Forward: {thread.Subject}",
            Subject = Prefixed("Fwd: ", thread.Subject, "fwd:", "fw:"),
            ThreadAccount = account,
            ThreadId = thread.Id,
            QuoteText = header + "\n" + original.Body,
            QuoteHtml = "<div class=\"gmail_quote\">" + ToHtml(header) + "<br>" + ToHtml(original.Body) + "</div>",
        };
        foreach (var attachment in original.Attachments)
        {
            draft.Attachments.Add(new ComposeAttachment
            {
                FileName = attachment.FileName,
                Fetch = ct => account.Gmail!.DownloadAttachmentAsync(original.Id, attachment, ct),
            });
        }
        return draft;
    }

    static List<Person> Distinct(IEnumerable<Person> people) =>
        people.GroupBy(p => p.Email, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();

    static string Prefixed(string prefix, string subject, params string[] existing) =>
        existing.Any(e => subject.TrimStart().StartsWith(e, StringComparison.OrdinalIgnoreCase)) ? subject : prefix + subject;

    static string ToHtml(string text) => WebUtility.HtmlEncode(text).Replace("\r\n", "\n").Replace("\n", "<br>");

    public static string Addresses(IEnumerable<Person> people) =>
        string.Join(", ", people.Select(p => new MailboxAddress(p.Name == p.Email ? "" : p.Name, p.Email).ToString()));

    // ---- Building the email ----

    /// <summary>Reads an address field. Returns null and a message if something in it isn't a valid address.</summary>
    public static List<MailboxAddress>? ParseRecipients(string text, out string? problem)
    {
        problem = null;
        text = text.Trim().TrimEnd(',', ';').Trim();
        if (text.Length == 0) return new();
        if (!InternetAddressList.TryParse(text.Replace(';', ','), out var list))
        {
            problem = "isn't a list of email addresses";
            return null;
        }
        var bad = list.Mailboxes.FirstOrDefault(m => !m.Address.Contains('@') || m.Address.EndsWith('@'));
        if (bad is not null)
        {
            problem = $"has \"{bad.Address}\", which isn't a complete email address";
            return null;
        }
        return list.Mailboxes.ToList();
    }

    public MimeMessage Build(IEnumerable<MailboxAddress> to, IEnumerable<MailboxAddress> cc, IEnumerable<MailboxAddress> bcc,
        string subject, string bodyHtml, string bodyText, IEnumerable<(string Name, byte[] Data)> files)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(From.Me.Name, From.Me.Email));
        message.To.AddRange(to);
        message.Cc.AddRange(cc);
        message.Bcc.AddRange(bcc);
        message.Subject = subject;
        if (!string.IsNullOrEmpty(InReplyTo)) message.Headers.Replace(HeaderId.InReplyTo, InReplyTo);
        if (!string.IsNullOrEmpty(References)) message.Headers.Replace(HeaderId.References, References);

        var builder = new BodyBuilder
        {
            HtmlBody = QuoteHtml.Length > 0 ? $"{bodyHtml}<br>{QuoteHtml}" : bodyHtml,
            TextBody = QuoteText.Length > 0 ? $"{bodyText}\n\n{QuoteText}" : bodyText,
        };
        foreach (var (name, data) in files) builder.Attachments.Add(name, data);
        message.Body = builder.ToMessageBody();
        return message;
    }

    /// <summary>The conversation to send into, only when sending from the account the conversation belongs to.</summary>
    public string? ThreadIdFor(Account sender) => sender == ThreadAccount ? ThreadId : null;
}
