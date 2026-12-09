namespace GmailReader;

/// <summary>Made-up mail for the accessibility prototype. Replaced by real Gmail data later.</summary>
static class SampleData
{
    public static List<Account> Create()
    {
        var now = DateTime.Now;
        var jane = new Person("Jane Doe", "jane.doe@example.com");
        var mike = new Person("Mike Chen", "mike.chen@example.org");
        var priya = new Person("Priya Patel", "priya@example.net");
        var tom = new Person("Tom Alvarez", "talvarez@example.com");
        var lena = new Person("Lena Fischer", "lena.fischer@example.org");
        var omar = new Person("Omar Haddad", "omar@example.net");
        var store = new Person("Riverside Books", "orders@riverside-books.example");
        var school = new Person("Evening Classes Office", "office@evening-classes.example");

        var personal = new Person("Sarah", "personal@example.com");
        var work = new Person("Sarah", "work@example.com");
        var volunteer = new Person("Sarah", "volunteer@example.com");
        var shopping = new Person("Sarah", "shopping@example.com");
        var classes = new Person("Sarah", "classes@example.com");

        return new List<Account>
        {
            new()
            {
                Name = "Personal",
                Me = personal,
                Threads = new()
                {
                    Thread("Lunch Friday?", unread: true,
                        Msg(personal, [jane], now.AddHours(-26), "Hi Jane,\nAre you free for lunch on Friday? I was thinking the Thai place on Main Street around noon.\n\nSarah"),
                        Msg(jane, [personal], now.AddHours(-20), "Friday works! Noon is perfect.\n\nOn " + now.AddHours(-26).ToString("ddd, MMM d, yyyy 'at' h:mm tt") + " Sarah <personal@example.com> wrote:\n> Hi Jane,\n> Are you free for lunch on Friday?"),
                        Msg(personal, [jane], now.AddHours(-19), "Great, see you then. I'll book a table for two."),
                        Msg(jane, [personal], now.AddMinutes(-42), "Quick change: could we do 12:30 instead? My morning meeting runs late. I attached the menu in case you want to look ahead, and a photo of the new patio.\n\nThanks!\nJane\n\n--\nJane Doe\nSent from my phone", ["Menu.pdf", "Patio.jpg"])),
                    Thread("Photos from the lake trip",
                        Msg(mike, [personal, jane, tom], now.AddHours(-30), "Hi all,\n\nHere are the photos from last weekend. The sunset ones came out really well. I put the rest in a shared album too: https://photos.example.com/lake-trip\n\nThe cabin was www.example.org/cabins, if you want to book it next year.\n\nMike", ["Lake 1.jpg", "Lake 2.jpg", "Lake 3.jpg"])),
                    Thread("A long letter to test braille panning", unread: true,
                        Msg(priya, [personal], now.AddDays(-3),
                            "Dear Sarah,\n\nIt has been far too long since I last wrote properly, so this is going to be a long one. Grab a cup of tea.\n\n" +
                            "First, the garden. The tomatoes finally came in after that cold spring, and we have more than we can possibly eat. I have been making sauce every weekend and freezing it in jars. If you come to visit next month I will send you home with at least six.\n\n" +
                            "Second, work. I have moved to the new team I mentioned. The people are lovely, the hours are better, and for the first time in years I am not answering email at ten at night. I did not realise how much that was wearing on me until it stopped.\n\n" +
                            "Third, and most exciting: we are finally planning the trip to Portugal. We are thinking about two weeks in late spring, starting in Lisbon and working our way down the coast. If you have any recommendations from your trip, please send them. Especially restaurants. Especially pastries.\n\n" +
                            "Finally, I wanted to say thank you for the card you sent in the summer. It arrived on a hard week and it meant a lot.\n\nWrite back when you can. No rush.\n\nLove,\nPriya")),
                    Thread("",
                        Msg(tom, [personal], now.AddDays(-5), "Forgot a subject line, sorry. Did you still want to borrow the ladder this weekend?")),
                    Thread("Book club this month",
                        Msg(jane, [personal], now.AddDays(-6), "We're reading the lighthouse novel this month. Meeting at my place on the 20th.")),
                },
            },
            new()
            {
                Name = "Work",
                Me = work,
                Threads = new()
                {
                    Thread("Q1 planning meeting notes", unread: true,
                        Msg(lena, [work, mike, priya, tom, omar], now.AddHours(-2), "Hi everyone,\n\nNotes from today's planning meeting are attached. Main decisions:\n- Launch date moves to March 12\n- Omar owns the vendor contract\n- We meet again next Tuesday\n\nPlease reply with any corrections by Thursday.\n\nLena", ["Q1 planning notes.docx", "Timeline.xlsx"], cc: [jane])),
                    Thread("Re: Vendor contract", unread: true,
                        Msg(work, [omar], now.AddDays(-1), "Omar, can you send me the latest draft of the contract when you have it?"),
                        Msg(omar, [work], now.AddHours(-4), "Here it is. I marked the two clauses legal wants to change.\n\n-----Original Message-----\nFrom: Sarah\nSent: yesterday\nOmar, can you send me the latest draft of the contract when you have it?", ["Contract draft v3.pdf"])),
                    Thread("Office closed Monday",
                        Msg(tom, [work], now.AddDays(-2), "Reminder: the office is closed on Monday for the holiday. Enjoy the long weekend.")),
                },
            },
            new()
            {
                Name = "Volunteer",
                Me = volunteer,
                Threads = new()
                {
                    Thread("Saturday food bank shift", unread: true,
                        Msg(omar, [volunteer, lena], now.AddHours(-6), "Thanks for signing up for Saturday. We start at 9 at the side entrance. Wear closed-toe shoes.")),
                    Thread("Newsletter draft",
                        Msg(jane, [volunteer], now.AddDays(-8), "Could you read over the newsletter draft before it goes out? Mostly checking the dates.", ["Newsletter December.docx"])),
                },
            },
            new()
            {
                Name = "Shopping",
                Me = shopping,
                Threads = new()
                {
                    Thread("Your order has shipped",
                        Msg(store, [shopping], now.AddHours(-10), "Good news! Your order of 2 items has shipped and should arrive Thursday. Your receipt is attached.", ["Receipt.pdf"])),
                },
            },
            new()
            {
                Name = "Classes",
                Me = classes,
                Threads = new()
                {
                    Thread("Spring schedule", unread: true,
                        Msg(school, [classes], now.AddDays(-1), "The spring class schedule is now available. Registration opens on the 15th.")),
                },
            },
        };
    }

    static MailThread Thread(string subject, params EmailMessage[] messages) => Thread(subject, false, messages);

    static MailThread Thread(string subject, bool unread, params EmailMessage[] messages) =>
        new() { Id = Guid.NewGuid().ToString("N"), Subject = subject, Messages = messages.ToList(), Unread = unread, InInbox = true };

    static EmailMessage Msg(Person from, Person[] to, DateTime date, string body, string[]? attachments = null, Person[]? cc = null) =>
        new()
        {
            From = from,
            To = to.ToList(),
            Cc = cc?.ToList() ?? new(),
            Date = date,
            Body = body,
            Attachments = attachments?.Select(a => new AttachmentInfo(a)).ToList() ?? new(),
            Links = Text.LinkFinder.FromText(body),
        };
}
