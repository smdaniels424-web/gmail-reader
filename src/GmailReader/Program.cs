namespace GmailReader;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        // "--sample" opens the made-up accounts used for accessibility testing.
        Application.Run(new MainForm(sampleMode: args.Contains("--sample")));
    }
}
