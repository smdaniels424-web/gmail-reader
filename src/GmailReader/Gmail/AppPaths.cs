namespace GmailReader.Gmail;

public static class AppPaths
{
    /// <summary>
    /// C:\Users\&lt;name&gt;\SarahAppData: all of the user's apps keep their data there, one folder each, so one folder holds
    /// everything to back up (Google Drive and File History) and to bring to a new PC (2026-12-20). SARAHAPPDATA moves it.
    /// The tokens go with it but only open on this PC (DPAPI); on a new one each account is signed in again.
    /// </summary>
    public static string SarahAppData => Environment.GetEnvironmentVariable("SARAHAPPDATA") is { Length: > 0 } folder ? folder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "SarahAppData");

    public static string DataFolder { get; } = Directory.CreateDirectory(Path.Combine(SarahAppData, "Gmail Reader")).FullName;

    /// <summary>The OAuth client file downloaded from Google Cloud.</summary>
    public static string ClientSecretFile => Path.Combine(DataFolder, "client_secret.json");
    public static string AccountsFile => Path.Combine(DataFolder, "accounts.json");
    public static string TokenFolder => Directory.CreateDirectory(Path.Combine(DataFolder, "tokens")).FullName;
}
