using GmailReader.Compose;
using GmailReader.Contacts;

namespace GmailReader.Tests;

/// <summary>
/// The message body must fill the wide column. NVDA reads a rich edit box by its on-screen lines,
/// so a narrow body splits every sentence into two- or three-word lines when arrowing and in braille.
/// </summary>
[Collection("Editor windows")]
public class ComposeLayoutTests
{
    [Fact]
    public void BodyAndSubjectFillTheFieldColumn()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var account = new Account { Name = "Personal", Me = new Person("Sam", "sam@example.com") };
                using var form = new ComposeForm(Draft.New(account), new[] { account }, new ContactIndex());
                form.Show();
                Application.DoEvents();

                var fields = AllControls(form).ToList();
                var to = fields.Single(c => c.AccessibleName == "To");
                var subject = fields.Single(c => c.AccessibleName == "Subject");
                var body = fields.OfType<RichTextEditor>().Single();

                Assert.Equal(to.Left, subject.Left);
                Assert.Equal(to.Width, subject.Width);
                Assert.Equal(to.Left, body.Left);
                Assert.Equal(to.Width, body.Width);
                Assert.True(body.Height > 200, $"body is only {body.Height} pixels tall");
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw error;
    }

    static IEnumerable<Control> AllControls(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(c => AllControls(c).Prepend(c));
}
