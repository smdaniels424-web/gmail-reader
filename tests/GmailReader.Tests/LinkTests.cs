using GmailReader.Text;

namespace GmailReader.Tests;

[Collection("Editor windows")]
public class LinkTests
{
    [Fact]
    public void FindsHtmlLinksWithTheirWordsOnceEach()
    {
        var html = "<p>Your order shipped. <a href=\"https://www.ups.com/track?n=1Z&amp;x=2\">Track   your\norder</a></p>" +
                   "<a href=\"https://www.ups.com/track?n=1Z&amp;x=2\">Track again</a>" +
                   "<a href=\"#top\">Top</a><a href=\"javascript:void(0)\">Script</a>" +
                   "<a href=\"https://shop.example.com\"><img alt=\"Shop logo\"></a>" +
                   "<a href=\"mailto:help@shop.example.com\">help@shop.example.com</a>";
        var links = LinkFinder.FromHtml(html);
        Assert.Equal(new[]
        {
            "Track your order, ups.com",
            "Shop logo, shop.example.com",
            "Email help@shop.example.com",
        }, links.Select(l => l.ToString()));
        Assert.Equal("https://www.ups.com/track?n=1Z&x=2", links[0].Url);
    }

    [Fact]
    public void FindsAddressesTypedInPlainText()
    {
        var links = LinkFinder.FromText("Album: https://photos.example.com/lake-trip. Cabin at www.example.org/cabins, or call.");
        Assert.Equal(new[] { "https://photos.example.com/lake-trip", "www.example.org/cabins" }, links.Select(l => l.ToString()));
        Assert.Equal("https://www.example.org/cabins", links[1].Url);
        Assert.Empty(LinkFinder.FromText("No links here, just a.b and 3.5"));
    }

    [Fact]
    public void EnterOpensTheSelectedLinkAndCloses()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var links = new List<MailLink> { new("First", "https://one.example.com"), new("Second", "https://two.example.com") };
                using var form = new LinksForm(links, "Jane Doe");
                string? opened = null;
                form.Open = url => opened = url;
                form.Show();
                Application.DoEvents();
                var list = form.Controls.OfType<ListBox>().Single();
                Assert.Equal("2 links. Press Enter to open one", list.AccessibleName);
                list.SelectedIndex = 1;
                form.OpenSelected();
                Assert.Equal("https://two.example.com", opened);
                Assert.Equal("Second", form.Opened?.Text);
                Assert.False(form.Visible);
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw error;
    }
}
