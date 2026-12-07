namespace GmailReader.Gmail;

public static class AppPaths
{
    public static string DataFolder { get; } = Directory.CreateDirectory(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GmailReader")).FullName;

    /// <summary>The OAuth client file downloaded from Google Cloud.</summary>
    public static string ClientSecretFile => Path.Combine(DataFolder, "client_secret.json");
    public static string AccountsFile => Path.Combine(DataFolder, "accounts.json");
    public static string TokenFolder => Directory.CreateDirectory(Path.Combine(DataFolder, "tokens")).FullName;
}
