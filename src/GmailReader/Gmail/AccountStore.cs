using System.Text.Json;

namespace GmailReader.Gmail;

public sealed class LinkedAccount
{
    /// <summary>Random id used as the key for this account's stored sign-in token.</summary>
    public required string Id { get; init; }
    public required string Email { get; init; }
    /// <summary>The short name you chose, such as "Work". Spoken when switching accounts.</summary>
    public required string Name { get; set; }
    /// <summary>Your name as Gmail shows it to people you email.</summary>
    public required string DisplayName { get; init; }
    /// <summary>Show the whole inbox, including Promotions, Social and Updates, instead of just the Primary tab.</summary>
    public bool WholeInbox { get; set; }
}

/// <summary>The list of linked accounts, in the order used for Ctrl+1 to Ctrl+9.</summary>
public static class AccountStore
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static List<LinkedAccount> Load()
    {
        if (!File.Exists(AppPaths.AccountsFile)) return new();
        return JsonSerializer.Deserialize<List<LinkedAccount>>(File.ReadAllText(AppPaths.AccountsFile)) ?? new();
    }

    public static void Save(List<LinkedAccount> accounts) =>
        File.WriteAllText(AppPaths.AccountsFile, JsonSerializer.Serialize(accounts, Options));
}
