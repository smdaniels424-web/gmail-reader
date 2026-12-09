using GmailReader.Gmail;
using GmailReader.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GmailReader.Printing;

/// <summary>
/// Makes a tidy PDF of a whole conversation or one message: the subject as a title, then each message
/// with From, To, Cc, date and attachments, then its text. Saved to the download folder from settings.
/// </summary>
public static class MailPdf
{
    static MailPdf()
    {
        // QuestPDF is free under its Community license for individuals and small organisations.
        QuestPDF.Settings.License = LicenseType.Community;
        // Don't fail on characters the font lacks (emoji and so on), or if Segoe UI can't be loaded; use what's there.
        QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
        // Load Windows' own Segoe UI (regular, semibold, bold) and its emoji font straight from the Fonts folder.
        var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        foreach (var file in new[] { "segoeui.ttf", "seguisb.ttf", "segoeuib.ttf", "seguiemj.ttf" })
        {
            try
            {
                using var stream = File.OpenRead(Path.Combine(fonts, file));
                QuestPDF.Drawing.FontManager.RegisterFont(stream);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Saves the PDF and returns its full path. <paramref name="wholeThread"/> leaves quoted earlier messages out, since they're in the PDF already.</summary>
    public static string Save(string folder, string subject, IReadOnlyList<EmailMessage> messages, bool wholeThread)
    {
        Directory.CreateDirectory(folder);
        subject = ItemText.SubjectOrPlaceholder(subject);
        var name = wholeThread || messages.Count != 1 ? subject : $"{subject} - {messages[0].From.Name}";
        var path = AttachmentSaver.UniquePath(folder, FileNameFor(name) + ".pdf");
        File.WriteAllBytes(path, Create(subject, messages, wholeThread));
        return path;
    }

    /// <summary>The subject as a file name, leaving out characters Windows doesn't allow: "Lunch: Friday?" becomes "Lunch Friday".</summary>
    static string FileNameFor(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var kept = string.Join(' ', new string(name.Select(c => invalid.Contains(c) ? ' ' : c).ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        return kept.Length == 0 ? "Email" : kept;
    }

    public static byte[] Create(string subject, IReadOnlyList<EmailMessage> messages, bool wholeThread) =>
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.Letter);
            page.Margin(54);
            page.DefaultTextStyle(x => x.FontFamily("Segoe UI", "Segoe UI Emoji").FontSize(11).LineHeight(1.25f));

            page.Header().PaddingBottom(12).Column(header =>
            {
                header.Item().Text(subject).FontSize(18).Bold();
                if (wholeThread) header.Item().Text(ItemText.Count(messages.Count, "message")).FontSize(10).FontColor(Colors.Grey.Darken2);
            });

            page.Content().Column(column =>
            {
                column.Spacing(16);
                for (int i = 0; i < messages.Count; i++)
                {
                    if (i > 0) column.Item().LineHorizontal(0.75f).LineColor(Colors.Grey.Lighten1);
                    column.Item().Element(c => Message(c, messages[i], wholeThread));
                }
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.DefaultTextStyle(x => x.FontSize(9).FontColor(Colors.Grey.Darken1));
                t.Span("Page ");
                t.CurrentPageNumber();
                t.Span(" of ");
                t.TotalPages();
            });
        })).GeneratePdf();

    static void Message(IContainer container, EmailMessage message, bool wholeThread) => container.Column(column =>
    {
        column.Spacing(2);
        Field(column, "From", message.From.ToString());
        if (message.To.Count > 0) Field(column, "To", string.Join("; ", message.To));
        if (message.Cc.Count > 0) Field(column, "Cc", string.Join("; ", message.Cc));
        Field(column, "Date", message.Date.ToString("dddd, MMMM d, yyyy, h:mm tt"));
        if (message.Attachments.Count > 0) Field(column, "Attachments", string.Join(", ", message.Attachments.Select(a => a.FileName)));

        var body = wholeThread ? BodyFormatter.StripQuoted(message.Body) : message.Body;
        if (body.Length == 0) body = message.Body;
        column.Item().PaddingTop(10).Column(text =>
        {
            text.Spacing(6);
            foreach (var paragraph in body.Replace("\r\n", "\n").Split("\n\n"))
                Paragraph(text, paragraph.Trim('\n'));
        });
    });

    static void Field(ColumnDescriptor column, string label, string value) =>
        column.Item().Text(t =>
        {
            t.Span(label + ": ").SemiBold();
            t.Span(value);
        });

    /// <summary>"Heading 2: Plan" lines (how received headings are turned into text) print as headings again.</summary>
    static void Paragraph(ColumnDescriptor column, string paragraph)
    {
        if (paragraph.Length == 0) return;
        foreach (var heading in Headings)
            if (paragraph.StartsWith(heading.Prefix, StringComparison.Ordinal) && !paragraph.Contains('\n'))
            {
                column.Item().PaddingTop(4).Text(paragraph[heading.Prefix.Length..]).FontSize(heading.Size).Bold();
                return;
            }
        column.Item().Text(paragraph);
    }

    static readonly (string Prefix, float Size)[] Headings =
        { ("Heading 1: ", 16), ("Heading 2: ", 14.5f), ("Heading 3: ", 13), ("Heading 4: ", 12), ("Heading 5: ", 11.5f), ("Heading 6: ", 11) };
}
