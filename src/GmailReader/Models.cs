using GmailReader.Gmail;

namespace GmailReader;

public sealed record Person(string Name, string Email)
{
    public override string ToString() => Name == Email ? Email : $"{Name} <{Email}>";
}

/// <summary>
/// An attachment on a received message. Large ones are fetched by <see cref="GmailAttachmentId"/>;
/// small ones may come with their data already included.
/// </summary>
public sealed record AttachmentInfo(string FileName, string? GmailAttachmentId = null, string? InlineData = null);

public sealed class EmailMessage
{
    public string Id { get; init; } = "";
    public required Person From { get; init; }
    public required List<Person> To { get; init; }
    public List<Person> Cc { get; init; } = new();
    public required DateTime Date { get; init; }
    public required string Body { get; init; }
    public List<AttachmentInfo> Attachments { get; init; } = new();
    public List<Text.MailLink> Links { get; init; } = new();

    /// <summary>This message itself has Gmail's inbox label, so undoing an archive puts back just the right ones.</summary>
    public bool InInbox { get; init; }

    // Needed later so replies stay in the same Gmail thread.
    public string MessageIdHeader { get; init; } = "";
    public string References { get; init; } = "";
}

public sealed class MailThread
{
    public string Id { get; init; } = "";
    public required string Subject { get; init; }
    public required List<EmailMessage> Messages { get; init; }
    public bool Unread { get; set; }
    public bool Starred { get; set; }
    /// <summary>At least one message in the conversation is in the inbox.</summary>
    public bool InInbox { get; set; }
    /// <summary>Muted in Gmail: new replies skip the inbox.</summary>
    public bool Muted { get; set; }
    /// <summary>Every message is in the trash (found by searching).</summary>
    public bool InTrash { get; set; }
    public bool InSpam { get; set; }
    /// <summary>Your sent message that nobody has answered yet, shown in the inbox as a reminder.</summary>
    public bool AwaitingReply { get; set; }

    public EmailMessage Latest => Messages[^1];
    public int AttachmentCount => Messages.Sum(m => m.Attachments.Count);
}

public enum LoadState { NotLoaded, Loading, Loaded, Failed }

public sealed class Account
{
    public required string Name { get; set; }
    public required Person Me { get; set; }
    public List<MailThread> Threads { get; set; } = new();

    /// <summary>Null for sample-data accounts.</summary>
    public GmailAccount? Gmail { get; init; }
    public LoadState State { get; set; } = LoadState.Loaded;
    public string? Error { get; set; }
    /// <summary>Where the next page of older conversations starts, or null when everything is loaded.</summary>
    public string? NextPageToken { get; set; }

    /// <summary>What Control+Z takes back, latest first.</summary>
    public Stack<UndoStep> Undo { get; } = new();

    public int UnreadCount => Threads.Count(t => t.Unread);
}

public enum MailAction { Reply, ReplyAll, Forward, DownloadAttachments, Print, Links }
