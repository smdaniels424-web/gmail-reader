using System.Text;
using GmailReader.Gmail;
using Google.Apis.Gmail.v1.Data;
using GmailThread = Google.Apis.Gmail.v1.Data.Thread;
using Message = Google.Apis.Gmail.v1.Data.Message;

namespace GmailReader.Tests;

public class GmailParserTests
{
    static string B64Url(string s) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    static MessagePartHeader H(string name, string value) => new() { Name = name, Value = value };

    static Message Msg(string id, string from, string to, string? cc, MessagePart body, params string[] labels) => new()
    {
        Id = id,
        InternalDate = 1_765_000_000_000,
        LabelIds = labels,
        Payload = new MessagePart
        {
            MimeType = "multipart/mixed",
            Headers = new List<MessagePartHeader>
            {
                H("From", from), H("To", to), H("Cc", cc ?? ""), H("Subject", "Lunch Friday?"), H("Message-ID", $"<{id}@mail.example>"),
            },
            Parts = new List<MessagePart> { body },
        },
    };

    [Fact]
    public void ParsesThreadWithPlainTextHtmlAndAttachments()
    {
        var alternative = new MessagePart
        {
            MimeType = "multipart/alternative",
            Parts = new List<MessagePart>
            {
                new() { MimeType = "text/plain", Body = new MessagePartBody { Data = B64Url("Plain body ✓") } },
                new() { MimeType = "text/html", Body = new MessagePartBody { Data = B64Url("<p>HTML body</p>") } },
            },
        };
        var htmlOnly = new MessagePart
        {
            MimeType = "multipart/mixed",
            Parts = new List<MessagePart>
            {
                new() { MimeType = "text/html", Body = new MessagePartBody { Data = B64Url("<p>Only <b>HTML</b></p>") } },
                new() { MimeType = "application/pdf", Filename = "Menu.pdf", Body = new MessagePartBody { AttachmentId = "att1" } },
                new()
                {
                    MimeType = "image/png", Filename = "logo.png", Body = new MessagePartBody { AttachmentId = "att2" },
                    Headers = new List<MessagePartHeader> { H("Content-Disposition", "inline; filename=logo.png"), H("Content-ID", "<logo>") },
                },
            },
        };

        var thread = new GmailThread
        {
            Id = "t1",
            Messages = new List<Message>
            {
                Msg("m1", "Sarah <me@example.com>", "\"Doe, Jane\" <jane@example.com>", null, alternative, "SENT"),
                Msg("m2", "Jane Doe <jane@example.com>", "me@example.com", "Mike <mike@example.org>, tom@example.com", htmlOnly, "INBOX", "UNREAD"),
                Msg("m3", "Spam <x@example.com>", "me@example.com", null, alternative, "TRASH"),
            },
        };

        var parsed = GmailParser.ToThread(thread)!;

        Assert.Equal("t1", parsed.Id);
        Assert.Equal("Lunch Friday?", parsed.Subject);
        Assert.True(parsed.Unread);
        Assert.False(parsed.Starred);
        Assert.Equal(2, parsed.Messages.Count); // trashed message left out

        var first = parsed.Messages[0];
        Assert.Equal("Plain body ✓", first.Body);
        Assert.Equal(new Person("Doe, Jane", "jane@example.com"), first.To.Single());

        var second = parsed.Messages[1];
        Assert.Equal("Only HTML", second.Body);
        Assert.Equal(new Person("Jane Doe", "jane@example.com"), second.From);
        Assert.Equal(new[] { "Mike", "tom@example.com" }, second.Cc.Select(p => p.Name));
        Assert.Equal(new AttachmentInfo("Menu.pdf", "att1"), second.Attachments.Single()); // inline logo skipped
        Assert.Equal("<m2@mail.example>", second.MessageIdHeader);
        Assert.True(parsed.InInbox);
        Assert.False(parsed.Muted);
        Assert.False(parsed.InTrash);
    }

    [Fact]
    public void NotesMutedTrashedAndSpamConversations()
    {
        var body = new MessagePart { MimeType = "text/plain", Body = new MessagePartBody { Data = B64Url("Hi") } };
        GmailThread One(params string[] labels) => new() { Id = "t", Messages = new List<Message> { Msg("m", "a@example.com", "me@example.com", null, body, labels) } };

        var muted = GmailParser.ToThread(One(GmailAccount.MutedLabel))!;
        Assert.True(muted.Muted);
        Assert.False(muted.InInbox);
        Assert.True(GmailParser.ToThread(One("TRASH"))!.InTrash);
        Assert.True(GmailParser.ToThread(One("SPAM"))!.InSpam);
    }
}
