using GmailReader.Compose;
using GmailReader.Contacts;
using GmailReader.Gmail;
using MimeKit;

namespace GmailReader.Tests;

public class DraftTests
{
    static readonly Person Me = new("Sarah", "me@example.com");
    static readonly Person Jane = new("Jane Doe", "jane@example.com");
    static readonly Person Mike = new("Mike Chen", "mike@example.org");
    static readonly Person Tom = new("Tom", "tom@example.com");

    static Account Account() => new() { Name = "Personal", Me = Me };

    static (MailThread Thread, EmailMessage Message) Thread(Person from, List<Person> to, List<Person>? cc = null)
    {
        var message = new EmailMessage
        {
            Id = "m1", From = from, To = to, Cc = cc ?? new(), Date = new DateTime(2026, 12, 7, 15, 42, 0),
            Body = "Lunch Friday?\nAt noon.", MessageIdHeader = "<abc@mail.example>", References = "<root@mail.example>",
            Attachments = new() { new AttachmentInfo("Menu.pdf", "att1") },
        };
        return (new MailThread { Id = "t1", Subject = "Lunch", Messages = new() { message } }, message);
    }

    [Fact]
    public void ReplyGoesToSenderAndKeepsThreadHeaders()
    {
        var (thread, message) = Thread(Jane, new() { Me, Mike }, new() { Tom });
        var draft = Draft.Reply(Account(), thread, message, all: false);

        Assert.Equal("\"Jane Doe\" <jane@example.com>", draft.To);
        Assert.Equal("", draft.Cc);
        Assert.Equal("Re: Lunch", draft.Subject);
        Assert.Equal("t1", draft.ThreadId);
        Assert.Equal("<abc@mail.example>", draft.InReplyTo);
        Assert.Equal("<root@mail.example> <abc@mail.example>", draft.References);
        Assert.StartsWith("On Mon, Dec 7, 2026 at 3:42 PM Jane Doe <jane@example.com> wrote:\n> Lunch Friday?", draft.QuoteText);
    }

    [Fact]
    public void ReplyAllLeavesYouOut()
    {
        var (thread, message) = Thread(Jane, new() { Me, Mike }, new() { Tom, Me });
        var draft = Draft.Reply(Account(), thread, message, all: true);

        Assert.Equal("\"Jane Doe\" <jane@example.com>, \"Mike Chen\" <mike@example.org>", draft.To);
        Assert.Equal("\"Tom\" <tom@example.com>", draft.Cc);
    }

    [Fact]
    public void ReplyToYourOwnMessageGoesToItsRecipients()
    {
        var (thread, message) = Thread(Me, new() { Jane });
        Assert.Equal("\"Jane Doe\" <jane@example.com>", Draft.Reply(Account(), thread, message, all: false).To);
    }

    [Fact]
    public void ForwardKeepsAttachmentsAndDoesNotDoublePrefix()
    {
        var (thread, message) = Thread(Jane, new() { Me });
        var twice = new MailThread { Id = "t2", Subject = "Fwd: Lunch", Messages = thread.Messages };
        var draft = Draft.Forward(Account(), thread, message);

        Assert.Equal("Fwd: Lunch", draft.Subject);
        Assert.Equal("Fwd: Lunch", Draft.Forward(Account(), twice, message).Subject);
        Assert.Equal("Menu.pdf", draft.Attachments.Single().FileName);
        Assert.Contains("---------- Forwarded message ---------", draft.QuoteText);
        Assert.Equal("", draft.To);
    }

    [Fact]
    public void BuildsMimeMessageWithQuoteAndHeaders()
    {
        var (thread, message) = Thread(Jane, new() { Me });
        var draft = Draft.Reply(Account(), thread, message, all: false);
        var mime = draft.Build(Draft.ParseRecipients(draft.To, out _)!, new List<MailboxAddress>(), new List<MailboxAddress>(),
            draft.Subject, "<div>Yes!</div>", "Yes!", new[] { ("notes.txt", "hi"u8.ToArray()) });

        Assert.Equal("Sarah", ((MailboxAddress)mime.From.Single()).Name);
        Assert.Equal("<abc@mail.example>", mime.Headers[HeaderId.InReplyTo]);
        Assert.Contains("<div>Yes!</div><br><div class=\"gmail_quote\">", mime.HtmlBody);
        Assert.StartsWith("Yes!\n\nOn ", mime.TextBody.Replace("\r\n", "\n"));
        Assert.Equal("notes.txt", mime.Attachments.OfType<MimePart>().Single().FileName);
    }

    [Theory]
    [InlineData("jane@example.com", 1)]
    [InlineData("\"Doe, Jane\" <jane@example.com>, mike@example.org,  ", 2)]
    [InlineData("jane@example.com; mike@example.org", 2)]
    [InlineData("", 0)]
    public void ParsesRecipientFields(string text, int count) =>
        Assert.Equal(count, Draft.ParseRecipients(text, out _)!.Count);

    [Fact]
    public void RejectsIncompleteAddresses()
    {
        Assert.Null(Draft.ParseRecipients("jane", out var problem));
        Assert.Contains("isn't a complete email address", problem);
    }
}

public class ContactIndexTests
{
    static ContactIndex Sample()
    {
        var index = new ContactIndex();
        var recent = DateTime.Now.AddDays(-2);
        index.AddSent(new Person("Jennifer Smith", "jen.smith@acme.com"), recent);
        index.AddSent(new Person("Jennifer Smith", "jen.smith@acme.com"), recent);
        index.AddReceived(new Person("Jenny Lopez", "jlopez@example.org"), DateTime.Now.AddYears(-2));
        index.AddReceived(new Person("Acme Alerts", "noreply@acme.com"), recent);
        index.AddGoogleContact(new Person("Dr. Patel", "office@clinic.example"));
        return index;
    }

    [Fact]
    public void MatchesStartOfAnyWordInNameOrAddress()
    {
        var index = Sample();
        Assert.Equal("jen.smith@acme.com", index.Search("smith", Array.Empty<string>()).Single().Email);
        Assert.Equal("jen.smith@acme.com", index.Search("acme", Array.Empty<string>()).Single().Email); // noreply hidden
        Assert.Equal("office@clinic.example", index.Search("clinic", Array.Empty<string>()).Single().Email);
        Assert.Equal("office@clinic.example", index.Search("pat", Array.Empty<string>()).Single().Email);
        Assert.Empty(index.Search("mith", Array.Empty<string>()));
    }

    [Fact]
    public void RanksPeopleYouWriteToFirstAndSkipsOnesAlreadyAdded()
    {
        var index = Sample();
        Assert.Equal(new[] { "jen.smith@acme.com", "jlopez@example.org" }, index.Search("jen", Array.Empty<string>()).Select(e => e.Email));
        Assert.Equal(new[] { "jlopez@example.org" }, index.Search("jen", new[] { "JEN.SMITH@acme.com" }).Select(e => e.Email));
        Assert.Equal("Jennifer Smith", index.Search("jennifer s", Array.Empty<string>()).Single().Name);
    }

    [Fact]
    public void AddressQuotesNamesThatNeedIt()
    {
        var index = new ContactIndex();
        index.AddSent(new Person("Doe, Jane", "jane@example.com"), DateTime.Now);
        var entry = index.Search("jane", Array.Empty<string>()).Single();
        Assert.Equal("\"Doe, Jane\" <jane@example.com>", entry.Address);
        Assert.Equal("Doe, Jane <jane@example.com>", entry.Display);
    }

    [Theory]
    [InlineData("jen", 3, 0)]
    [InlineData("a@b.com, jen", 12, 8)]
    [InlineData("\"Doe, Jane\" <j@x.com>, mi", 25, 22)]
    public void FindsTheAddressBeingTyped(string text, int caret, int expectedStart) =>
        Assert.Equal(expectedStart, ComposeForm.TokenStart(text, caret));
}

public class AttachmentSaverTests
{
    [Fact]
    public void NeverOverwritesAndCleansNames()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.Equal("a_b.pdf", AttachmentSaver.SafeFileName("a/b.pdf"));
            File.WriteAllText(Path.Combine(folder, "Report.pdf"), "");
            File.WriteAllText(Path.Combine(folder, "Report (2).pdf"), "");
            Assert.Equal(Path.Combine(folder, "Report (3).pdf"), AttachmentSaver.UniquePath(folder, "Report.pdf"));
        }
        finally { Directory.Delete(folder, true); }
    }
}
