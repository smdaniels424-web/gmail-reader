using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GmailReader.Gmail;

namespace GmailReader.Contacts;

public sealed class ContactEntry
{
    public required string Email { get; init; }
    public string Name { get; set; } = "";
    public int SentCount { get; set; }
    public int ReceivedCount { get; set; }
    public bool InGoogleContacts { get; set; }
    public DateTime LastSeen { get; set; }

    /// <summary>How the suggestion is read out and inserted: "Jane Doe &lt;jane@example.com&gt;".</summary>
    public string Display => string.IsNullOrWhiteSpace(Name) || Name.Equals(Email, StringComparison.OrdinalIgnoreCase)
        ? Email
        : $"{Name} <{Email}>";

    /// <summary>The same, but quoted where needed so it can be typed into an address field.</summary>
    public string Address => new MimeKit.MailboxAddress(Name == Email ? "" : Name, Email).ToString();
}

/// <summary>
/// Everyone you've emailed or heard from, across all linked accounts, ranked for recipient suggestions.
/// Saved to disk encrypted, so suggestions work immediately when the app starts.
/// </summary>
public sealed class ContactIndex
{
    static string FilePath => Path.Combine(AppPaths.DataFolder, "contacts.bin");

    readonly Dictionary<string, ContactEntry> byEmail = new(StringComparer.OrdinalIgnoreCase);

    public int Count => byEmail.Count;

    ContactEntry Get(Person p)
    {
        if (!byEmail.TryGetValue(p.Email, out var entry))
            byEmail[p.Email] = entry = new ContactEntry { Email = p.Email };
        // A real name beats a bare email address.
        if (!string.IsNullOrWhiteSpace(p.Name) && !p.Name.Equals(p.Email, StringComparison.OrdinalIgnoreCase)
            && (entry.Name.Length == 0 || entry.Name.Equals(entry.Email, StringComparison.OrdinalIgnoreCase)))
            entry.Name = p.Name;
        return entry;
    }

    static bool IsUsable(Person p) => p.Email.Contains('@');

    public void AddSent(Person p, DateTime date)
    {
        if (!IsUsable(p)) return;
        var e = Get(p);
        e.SentCount++;
        if (date > e.LastSeen) e.LastSeen = date;
    }

    public void AddReceived(Person p, DateTime date)
    {
        if (!IsUsable(p)) return;
        var e = Get(p);
        e.ReceivedCount++;
        if (date > e.LastSeen) e.LastSeen = date;
    }

    public void AddGoogleContact(Person p)
    {
        if (!IsUsable(p)) return;
        var e = Get(p);
        e.InGoogleContacts = true;
        // Names saved in Google are the most trustworthy.
        if (!string.IsNullOrWhiteSpace(p.Name) && !p.Name.Equals(p.Email, StringComparison.OrdinalIgnoreCase)) e.Name = p.Name;
    }

    /// <summary>
    /// Counts the people in loaded conversations: mail you sent counts as "sent to", the rest as "heard from".
    /// Pass includeSent false when sent mail is already counted from a scan of the Sent folder.
    /// </summary>
    public void AddThreads(IEnumerable<MailThread> threads, IReadOnlyCollection<string> myEmails, bool includeSent = true)
    {
        foreach (var message in threads.SelectMany(t => t.Messages))
        {
            bool fromMe = myEmails.Contains(message.From.Email, StringComparer.OrdinalIgnoreCase);
            if (fromMe)
            {
                if (includeSent)
                    foreach (var p in message.To.Concat(message.Cc)) AddSent(p, message.Date);
            }
            else
                AddReceived(message.From, message.Date);
        }
    }

    /// <summary>Best matches for what you've typed so far. Every word you type must start a word of the name or address.</summary>
    public List<ContactEntry> Search(string query, IReadOnlyCollection<string> excludeEmails, int max = 8)
    {
        var terms = query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (terms.Length == 0) return new();

        return byEmail.Values
            .Where(e => !excludeEmails.Contains(e.Email, StringComparer.OrdinalIgnoreCase))
            .Select(e => (Entry: e, Words: WordsOf(e)))
            .Where(x => terms.All(t => x.Words.Any(w => w.StartsWith(t, StringComparison.Ordinal))))
            .Where(x => x.Entry.SentCount > 0 || x.Entry.InGoogleContacts || !LooksAutomated(x.Entry.Email))
            .OrderByDescending(x => Score(x.Entry))
            .ThenBy(x => x.Entry.Display, StringComparer.OrdinalIgnoreCase)
            .Take(max)
            .Select(x => x.Entry)
            .ToList();
    }

    static string[] WordsOf(ContactEntry e)
    {
        var email = e.Email.ToLowerInvariant();
        return e.Name.ToLowerInvariant().Split(new[] { ' ', ',', '(', ')', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries)
            .Concat(email.Split(new[] { '@', '.', '_', '-', '+' }, StringSplitOptions.RemoveEmptyEntries))
            .Append(email)
            .ToArray();
    }

    static bool LooksAutomated(string email)
    {
        var local = email.Split('@')[0].ToLowerInvariant();
        return local.Contains("noreply") || local.Contains("no-reply") || local.Contains("donotreply")
            || local.Contains("do-not-reply") || local.StartsWith("notification") || local.StartsWith("mailer-daemon");
    }

    /// <summary>People you write to beat people who only write to you; recent beats old.</summary>
    public static double Score(ContactEntry e)
    {
        double score = e.SentCount * 5 + Math.Min(e.ReceivedCount, 20) + (e.InGoogleContacts ? 10 : 0);
        var age = DateTime.Now - e.LastSeen;
        if (age < TimeSpan.FromDays(30)) score += 15;
        else if (age < TimeSpan.FromDays(365)) score += 5;
        return score;
    }

    // ---- Saving ----

    /// <summary>Replaces the counts with a fresh scan, keeping names learned earlier.</summary>
    public void ResetCounts()
    {
        foreach (var e in byEmail.Values)
        {
            e.SentCount = e.ReceivedCount = 0;
            e.InGoogleContacts = false;
        }
    }

    /// <summary>When the saved suggestions were last rebuilt, or null if there are none.</summary>
    public static DateTime? LastBuilt => File.Exists(FilePath) ? File.GetLastWriteTime(FilePath) : null;

    public static ContactIndex Load()
    {
        var index = new ContactIndex();
        try
        {
            if (!File.Exists(FilePath)) return index;
            var json = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), null, DataProtectionScope.CurrentUser));
            foreach (var e in JsonSerializer.Deserialize<List<ContactEntry>>(json) ?? new())
                index.byEmail[e.Email] = e;
        }
        catch (Exception e) when (e is CryptographicException or JsonException or IOException)
        {
            // A damaged cache is simply rebuilt.
        }
        return index;
    }

    public void Save()
    {
        var json = JsonSerializer.Serialize(byEmail.Values.ToList());
        File.WriteAllBytes(FilePath, ProtectedData.Protect(Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser));
    }
}
