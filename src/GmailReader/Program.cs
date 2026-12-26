using System.Runtime.InteropServices;

namespace GmailReader;

static class Program
{
    /// <summary>Sent by a second copy of the app to tell the running one to come to the front.</summary>
    public static readonly int ShowMessage = RegisterWindowMessage("GmailReader.Show");

    /// <summary>Sent by "GmailReader.exe --quit" (before installing a new build) to end the running copy, which Alt+F4 only hides.</summary>
    public static readonly int QuitMessage = RegisterWindowMessage("GmailReader.Quit");

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--quit")) { PostMessage((IntPtr)0xFFFF, QuitMessage, IntPtr.Zero, IntPtr.Zero); return; }

        // "--sample" opens the made-up accounts used for accessibility testing.
        bool sample = args.Contains("--sample");

        // Only one copy runs. Starting it again (from the shortcut or its key) brings the open one forward.
        // Sample mode stays out of this so it can run alongside the real app.
        bool first = true;
        using var mutex = sample ? null : new Mutex(true, @"Local\GmailReader.SingleInstance", out first);
        if (!first)
        {
            AllowSetForegroundWindow(-1);
            PostMessage((IntPtr)0xFFFF, ShowMessage, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(sampleMode: sample));
        GC.KeepAlive(mutex);
    }
}
