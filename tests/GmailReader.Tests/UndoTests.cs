using System.Runtime.InteropServices;

namespace GmailReader.Tests;

/// <summary>Control+Z in the lists, driven in a sample-data window with the real key messages.</summary>
[Collection("Editor windows")]
public class UndoTests
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    const int WmChar = 0x102;

    static MailThread T(string id) => new() { Id = id, Subject = id, Messages = new() };
    static string Ids(List<MailThread> threads) => string.Join(" ", threads.Select(t => t.Id));

    [Theory]
    [InlineData("a c", "a b c")]
    [InlineData("new a c", "new a b c")] // new mail came in
    [InlineData("new c", "new b c")]     // the one above is gone
    [InlineData("a", "a b")]
    [InlineData("", "b")]
    [InlineData("a b c", "a b c")]       // already back, after a reload
    public void GoesBackNextToItsOldNeighbours(string now, string expected)
    {
        var threads = now.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(T).ToList();
        UndoStep.PutBack(threads, new() { "a", "b", "c" }, T("b"));
        Assert.Equal(expected, Ids(threads));
    }

    static void InSampleWindow(Action<MainForm, Func<ListBox>, Action<char>> test)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var form = new MainForm(sampleMode: true);
                form.Show();
                Application.DoEvents();
                ListBox List() => form.Controls.OfType<ListBox>().Single(l => l.Visible);
                test(form, List, key => SendMessage(List().Handle, WmChar, (IntPtr)key, IntPtr.Zero));
            }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw error;
    }

    static string[] Items(ListBox list) => list.Items.Cast<object>().Select(i => i.ToString()!).ToArray();

    [Theory]
    [InlineData('e')]
    [InlineData('E')]
    [InlineData('#')]
    [InlineData('s')]
    [InlineData('I')]
    [InlineData('U')]
    public void EachActionCanBeUndone(char key) => InSampleWindow((form, list, press) =>
    {
        list().SelectedIndex = key == 'U' ? 1 : 0; // the second one is already read
        int index = list().SelectedIndex;
        var before = Items(list());
        press(key);
        Assert.NotEqual(before, Items(list()));
        list().SelectedIndex = list().Items.Count - 1;

        form.UndoLast();
        Assert.Equal(before, Items(list()));
        Assert.Equal(index, list().SelectedIndex);
    });

    [Fact]
    public void PressingAgainUndoesTheOneBefore() => InSampleWindow((form, list, press) =>
    {
        var before = Items(list());
        list().SelectedIndex = 1;
        press('e');
        press('#');
        press('s');
        Assert.Equal(before.Length - 2, list().Items.Count);
        for (int i = 0; i < 3; i++) form.UndoLast();
        Assert.Equal(before, Items(list()));
        Assert.Equal(1, list().SelectedIndex);
        form.UndoLast(); // nothing left
        Assert.Equal(before, Items(list()));
    });
}
