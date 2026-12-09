using GmailReader.Printing;

namespace GmailReader.Tests;

public class MailPdfTests
{
    static readonly Person Me = new("Sarah", "me@example.com");
    static readonly Person Jane = new("Jane Doe", "jane@example.com");

    static List<EmailMessage> Conversation() => new()
    {
        new EmailMessage { From = Me, To = new() { Jane }, Date = new DateTime(2026, 12, 7, 15, 42, 0), Body = "Hi Jane,\n\nAre you free for lunch on Friday?\n\nSarah" },
        new EmailMessage
        {
            From = Jane, To = new() { Me }, Cc = new() { new Person("Mike", "mike@example.org") }, Date = new DateTime(2026, 12, 8, 9, 5, 0),
            Body = "Heading 2: Friday plan\n\nFriday works! Things to bring:\n\n• Umbrella 🌂\n• The menu\n\nOn Mon, Dec 7, 2026 at 3:42 PM Sarah <me@example.com> wrote:\n> Are you free for lunch on Friday?",
            Attachments = new() { new AttachmentInfo("Menu.pdf") },
        },
    };

    [Fact]
    public void SavesAConversationWithoutOverwriting()
    {
        var folder = Path.Combine(Path.GetTempPath(), "gmailreader-pdf-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = MailPdf.Save(folder, "Lunch: Friday?", Conversation(), wholeThread: true);
            var second = MailPdf.Save(folder, "Lunch: Friday?", Conversation(), wholeThread: true);
            Assert.Equal("Lunch Friday.pdf", Path.GetFileName(first));
            Assert.Equal("Lunch Friday (2).pdf", Path.GetFileName(second));
            Assert.StartsWith("%PDF", File.ReadAllText(first)[..4]);

            var one = MailPdf.Save(folder, "Lunch", Conversation().Take(1).ToList(), wholeThread: false);
            Assert.Equal("Lunch - Sarah.pdf", Path.GetFileName(one));

            // Set GMAILREADER_PDF_SAMPLE to a folder to keep a copy to look at.
            if (Environment.GetEnvironmentVariable("GMAILREADER_PDF_SAMPLE") is { Length: > 0 } keep)
                MailPdf.Save(keep, "Lunch Friday?", Conversation(), wholeThread: true);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
