using GmailReader.Text;

namespace GmailReader.Tests;

public class BodyFormatterTests
{
    [Fact]
    public void StripsGmailQuoteWrappedOverTwoLines()
    {
        var body = "Sounds good!\n\nOn Mon, Dec 7, 2026 at 3:42 PM Jane Doe <\njane@example.com> wrote:\n> Lunch Friday?";
        Assert.Equal("Sounds good!", BodyFormatter.StripQuoted(body));
    }

    [Fact]
    public void StripsSignatureAndOutlookHistory()
    {
        Assert.Equal("Hi", BodyFormatter.StripQuoted("Hi\n-- \nJane Doe\nSent from my phone"));
        Assert.Equal("Here it is.", BodyFormatter.StripQuoted("Here it is.\r\n\r\n-----Original Message-----\r\nFrom: Sarah"));
    }

    [Fact]
    public void KeepsOrdinaryTextStartingWithOn()
    {
        Assert.Equal("On Friday we meet.\nBring snacks.", BodyFormatter.StripQuoted("On Friday we meet.\nBring snacks."));
    }

    [Fact]
    public void RemovesInvisiblePaddingFromMarketingEmails() =>
        Assert.Equal("Unwrap 12 Days of Deals: Day 1\n\nShop now",
            BodyFormatter.RemoveInvisible("Unwrap 12 Days of Deals: Day 1 \u034F \u200C \u034F \u200C \u034F\u00AD\r\n\r\n\r\n\r\n   Shop now\uFEFF"));

    [Fact]
    public void OneLineCollapsesLineBreaks() =>
        Assert.Equal("a b c", BodyFormatter.OneLine(" a\r\n\r\n b\t c "));
}

public class ItemTextTests
{
    [Fact]
    public void AwaitingReplyNamesWhoItWasSentTo()
    {
        var me = new Person("Sarah", "me@example.com");
        var thread = new MailThread
        {
            Subject = "Appointment",
            AwaitingReply = true,
            Messages = new()
            {
                new EmailMessage
                {
                    From = me, To = new() { new Person("Dr. Patel", "office@clinic.example") },
                    Date = new DateTime(2025, 3, 4), Body = "Can I move my appointment?",
                },
            },
        };
        Assert.Equal("Sent to: Dr. Patel, Appointment. Can I move my appointment? Mar 4, 2025",
            ItemText.ForThread(thread, me));
        thread.Messages[0].Attachments.Add(new AttachmentInfo("Referral.pdf"));
        Assert.Equal("Sent to: Dr. Patel, Appointment, 1 attachment. Can I move my appointment? Mar 4, 2025",
            ItemText.ForThread(thread, me));
    }

    [Fact]
    public void DateAndRecipientsComeAfterTheMessage()
    {
        var me = new Person("Sarah", "me@example.com");
        var jane = new Person("Jane Doe", "jane@example.com");
        var first = new EmailMessage { From = me, To = new() { jane }, Date = new DateTime(2025, 3, 4), Body = "Lunch Friday?" };
        var reply = new EmailMessage { From = jane, To = new() { me }, Date = new DateTime(2025, 3, 5), Body = "Friday works" };
        var thread = new MailThread { Subject = "Lunch", Unread = true, Messages = new() { first, reply } };

        Assert.Equal("Unread. Jane Doe, Lunch, 2 messages. Friday works. Mar 5, 2025", ItemText.ForThread(thread, me));
        Assert.Equal("me. Lunch Friday? Mar 4, 2025, to Jane Doe", ItemText.ForMessage(first, me));
        Assert.Equal("Jane Doe. Mar 5, 2025, to me", ItemText.ForMessage(new EmailMessage { From = jane, To = new() { me }, Date = new DateTime(2025, 3, 5), Body = "" }, me));
    }
}

public class HtmlToTextTests
{
    [Fact]
    public void ConvertsBlocksListsAndEntities()
    {
        var html = "<html><head><style>p{}</style></head><body><p>Hi&nbsp;Sarah,</p><p>Items:</p>" +
                   "<ul><li>One</li><li>Two &amp; three</li></ul><div>Thanks<br>Jane</div></body></html>";
        Assert.Equal("Hi Sarah,\n\nItems:\n\n• One\n• Two & three\n\nThanks\nJane", HtmlToText.Convert(html));
    }

    [Fact]
    public void LabelsHeadingsAndNumbersOrderedLists()
    {
        // The test email sent from Gmail Reader on December 7, with the heading problem fixed.
        var html = "<div dir=\"ltr\"><h2>This is a test email</h2><div><br></div><h3>Test heading</h3><div>Steps:</div>" +
                   "<ol><li>first</li><li>second</li></ol><ul><li>bullet</li></ul><div>All the best, Sarah</div></div>";
        Assert.Equal("Heading 2: This is a test email\n\nHeading 3: Test heading\n\nSteps:\n\n1. first\n2. second\n\n• bullet\n\nAll the best, Sarah",
            HtmlToText.Convert(html));
        Assert.True(HtmlToText.HasStructure(html));
        Assert.False(HtmlToText.HasStructure("<div>Hello <b>there</b></div>"));
    }
}
