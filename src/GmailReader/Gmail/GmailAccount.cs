using Google.Apis.Auth.OAuth2;
using Google.Apis.Gmail.v1;
using Google.Apis.Gmail.v1.Data;
using Google.Apis.PeopleService.v1;
using Google.Apis.Http;
using Google.Apis.Services;
using Google.Apis.Util;
using Google.Apis.Upload;
using MimeKit;
using Message = Google.Apis.Gmail.v1.Data.Message;

namespace GmailReader.Gmail;

public sealed record ThreadPage(List<MailThread> Threads, string? NextPageToken);

/// <summary>One linked Gmail account: sign-in, reading and searching mail, sending, and simple changes like archive.</summary>
public sealed class GmailAccount
{
    // Contacts scopes are requested now so autocomplete can be added later without signing in again.
    static readonly string[] Scopes =
    {
        GmailService.Scope.GmailModify,
        PeopleServiceService.Scope.ContactsOtherReadonly,
        PeopleServiceService.Scope.ContactsReadonly,
    };

    // Exactly what Gmail shows in the Primary tab. (Excluding the other categories instead isn't the same:
    // Gmail shows some mail labeled Updates or Forums in Primary, and that mail went missing.)
    const string PrimaryInboxQuery = "in:inbox category:primary";

    UserCredential? credential;
    GmailService? service;

    public GmailAccount(LinkedAccount info) => Info = info;

    public LinkedAccount Info { get; }

    public string InboxQuery => Info.WholeInbox ? "in:inbox" : PrimaryInboxQuery;

    public static bool HasClientSecret => File.Exists(AppPaths.ClientSecretFile);

    static Task<UserCredential> AuthorizeAsync(string id, CancellationToken ct) =>
        GoogleWebAuthorizationBroker.AuthorizeAsync(
            GoogleClientSecrets.FromFile(AppPaths.ClientSecretFile).Secrets,
            Scopes, id, ct, new ProtectedDataStore(AppPaths.TokenFolder));

    static BaseClientService.Initializer Initializer(UserCredential credential) =>
        new() { HttpClientInitializer = credential, ApplicationName = "Gmail Reader" };

    /// <summary>
    /// Creates the Gmail connection. If Google says "slow down" (rate limit) or has a brief outage,
    /// the request waits and retries a few times instead of failing.
    /// </summary>
    static GmailService CreateGmail(UserCredential credential)
    {
        var gmail = new GmailService(Initializer(credential));
        gmail.HttpClient.MessageHandler.AddUnsuccessfulResponseHandler(new BackOffHandler(
            new BackOffHandler.Initializer(new ExponentialBackOff(TimeSpan.FromSeconds(1), 3))
            {
                MaxTimeSpan = TimeSpan.FromSeconds(8),
                HandleUnsuccessfulResponseFunc = r => (int)r.StatusCode is 403 or 429 or 500 or 503,
            }));
        return gmail;
    }

    /// <summary>Conversations already downloaded, by id, with Gmail's change counter at the time.</summary>
    readonly Dictionary<string, (ulong? HistoryId, MailThread Thread)> cache = new();

    /// <summary>Opens Google's sign-in page in the browser and returns the newly linked account.</summary>
    public static async Task<GmailAccount> LinkNewAsync(CancellationToken ct)
    {
        var id = Guid.NewGuid().ToString("N");
        var credential = await AuthorizeAsync(id, ct);
        var service = CreateGmail(credential);
        var profile = await service.Users.GetProfile("me").ExecuteAsync(ct);
        var sendAs = await service.Users.Settings.SendAs.List("me").ExecuteAsync(ct);
        var displayName = sendAs.SendAs?.FirstOrDefault(s => s.IsPrimary == true)?.DisplayName;

        var info = new LinkedAccount
        {
            Id = id,
            Email = profile.EmailAddress,
            Name = profile.EmailAddress,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? profile.EmailAddress : displayName,
        };
        return new GmailAccount(info) { credential = credential, service = service };
    }

    /// <summary>Signs out: revokes this app's access with Google and deletes the stored token.</summary>
    public async Task UnlinkAsync(CancellationToken ct)
    {
        try
        {
            await GetServiceAsync(ct);
            await credential!.RevokeTokenAsync(ct);
        }
        catch
        {
            // Still remove the local token even if Google can't be reached.
        }
        await ForgetTokenAsync();
    }

    /// <summary>Deletes the stored token without revoking it (used when the same account was linked twice).</summary>
    public Task ForgetTokenAsync() =>
        new ProtectedDataStore(AppPaths.TokenFolder).DeleteAsync<Google.Apis.Auth.OAuth2.Responses.TokenResponse>(Info.Id);

    /// <summary>Copies the OAuth client file downloaded from Google Cloud into the app's data folder.</summary>
    public static void InstallClientSecret(string path)
    {
        var secrets = GoogleClientSecrets.FromFile(path).Secrets;
        if (string.IsNullOrEmpty(secrets?.ClientId))
            throw new InvalidDataException("That file doesn't look like a Google OAuth client file.");
        File.Copy(path, AppPaths.ClientSecretFile, overwrite: true);
    }

    async Task<GmailService> GetServiceAsync(CancellationToken ct)
    {
        if (service is not null) return service;
        credential = await AuthorizeAsync(Info.Id, ct);
        return service = CreateGmail(credential);
    }

    // ---- Reading ----

    /// <summary>
    /// Loads one page of conversations matching a Gmail search, newest first like Gmail's own inbox, with full messages.
    /// Conversations that haven't changed since they were last downloaded come from memory,
    /// so checking for new mail costs very little of Gmail's per-minute allowance.
    /// </summary>
    /// <remarks>
    /// The order comes from Gmail's list of messages, which is sorted by each message's date. Gmail's list of
    /// conversations isn't: a conversation that started weeks ago and got new replies today can sit far down it.
    /// On 2026-12-09 one like that was 93rd there and 3rd in Gmail, so it never showed in the first 50.
    /// </remarks>
    public async Task<ThreadPage> LoadThreadsAsync(string query, int maxThreads, string? pageToken, CancellationToken ct)
    {
        var gmail = await GetServiceAsync(ct);
        var request = gmail.Users.Messages.List("me");
        request.Q = query;
        request.MaxResults = maxThreads;
        request.PageToken = pageToken;
        var response = await request.ExecuteAsync(ct);
        // Newest message first, so each conversation lands where its newest matching message is.
        var ids = (response.Messages ?? new List<Message>()).Select(m => m.ThreadId).Distinct().ToList();

        // Each conversation's change counter, to tell which ones in memory are still current. Gmail's conversation
        // list has them in one request; anything not in it is simply downloaded again. Only for the first page,
        // which is what checking for new mail loads every few minutes; later pages (Load more) are rare.
        var historyIds = new Dictionary<string, ulong?>();
        if (ids.Count > 0 && pageToken is null)
        {
            var summaries = gmail.Users.Threads.List("me");
            summaries.Q = query;
            summaries.MaxResults = 100;
            foreach (var summary in (await summaries.ExecuteAsync(ct)).Threads ?? new List<Google.Apis.Gmail.v1.Data.Thread>())
                historyIds[summary.Id] = summary.HistoryId;
        }

        using var gate = new SemaphoreSlim(4);
        var threads = await Task.WhenAll(ids.Select(async id =>
        {
            lock (cache)
            {
                if (historyIds.TryGetValue(id, out var historyId) && cache.TryGetValue(id, out var cached) && cached.HistoryId == historyId)
                    return cached.Thread;
            }
            await gate.WaitAsync(ct);
            try
            {
                var get = gmail.Users.Threads.Get("me", id);
                get.Format = UsersResource.ThreadsResource.GetRequest.FormatEnum.Full;
                var full = await get.ExecuteAsync(ct);
                var thread = GmailParser.ToThread(full);
                if (thread is not null)
                    lock (cache) cache[id] = (full.HistoryId, thread);
                return thread;
            }
            finally { gate.Release(); }
        }));
        return new ThreadPage(threads.OfType<MailThread>().ToList(), response.NextPageToken);
    }

    /// <summary>
    /// Conversations from the last few days where your message is the latest one and nothing is in the
    /// inbox, meaning nobody has replied yet. They're shown in the inbox as reminders.
    /// </summary>
    public async Task<List<MailThread>> LoadAwaitingReplyAsync(int days, CancellationToken ct)
    {
        var page = await LoadThreadsAsync($"in:sent newer_than:{days}d -in:inbox -in:trash -in:chats", 25, null, ct);
        return page.Threads
            .Where(t => !t.InInbox && t.Latest.From.Email.Equals(Info.Email, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public async Task<byte[]> DownloadAttachmentAsync(string messageId, AttachmentInfo attachment, CancellationToken ct)
    {
        if (attachment.InlineData is { } data) return Base64Url.Decode(data);
        var gmail = await GetServiceAsync(ct);
        var body = await gmail.Users.Messages.Attachments.Get("me", messageId, attachment.GmailAttachmentId).ExecuteAsync(ct);
        return Base64Url.Decode(body.Data);
    }

    // ---- Sending ----

    /// <summary>Sends a message. Uses Gmail's upload endpoint so large attachments (up to 25 MB) work.</summary>
    public async Task SendAsync(MimeMessage message, string? threadId, CancellationToken ct)
    {
        var gmail = await GetServiceAsync(ct);
        using var stream = new MemoryStream();
        await message.WriteToAsync(stream, ct);
        stream.Position = 0;

        var upload = gmail.Users.Messages.Send(new Message { ThreadId = threadId }, "me", stream, "message/rfc822");
        var progress = await upload.UploadAsync(ct);
        if (progress.Status != UploadStatus.Completed)
            throw progress.Exception ?? new IOException("Gmail didn't accept the message.");
    }

    // ---- Changes ----

    public Task ArchiveAsync(string threadId) => ModifyAsync(threadId, null, "INBOX");

    /// <summary>
    /// Gmail's label for muted conversations. Google's API documentation doesn't list it, so
    /// <see cref="MoveToInboxAsync"/> copes with Gmail refusing it.
    /// </summary>
    public const string MutedLabel = "MUTED";

    /// <summary>
    /// Brings a conversation back to the inbox: out of the trash or spam, and unmuted if <paramref name="unmute"/>.
    /// Returns false if it reached the inbox but Gmail wouldn't unmute it.
    /// </summary>
    public async Task<bool> MoveToInboxAsync(string threadId, bool inTrash, bool unmute)
    {
        var gmail = await GetServiceAsync(CancellationToken.None);
        if (inTrash) await gmail.Users.Threads.Untrash("me", threadId).ExecuteAsync();
        var remove = new List<string> { "SPAM" };
        if (unmute) remove.Add(MutedLabel);
        try
        {
            await gmail.Users.Threads.Modify(new ModifyThreadRequest { AddLabelIds = new[] { "INBOX" }, RemoveLabelIds = remove }, "me", threadId).ExecuteAsync();
            return true;
        }
        catch (Google.GoogleApiException) when (unmute)
        {
            await gmail.Users.Threads.Modify(new ModifyThreadRequest { AddLabelIds = new[] { "INBOX" }, RemoveLabelIds = new[] { "SPAM" } }, "me", threadId).ExecuteAsync();
            return false;
        }
    }

    /// <summary>Archives several conversations with one request (Gmail's batch change costs the same as five single ones).</summary>
    public async Task ArchiveManyAsync(IEnumerable<MailThread> threads)
    {
        var ids = threads.SelectMany(t => t.Messages).Select(m => m.Id).Where(id => id.Length > 0).ToList();
        if (ids.Count == 0) return;
        var gmail = await GetServiceAsync(CancellationToken.None);
        foreach (var chunk in ids.Chunk(1000)) // Gmail's limit per request
            await gmail.Users.Messages.BatchModify(new BatchModifyMessagesRequest { Ids = chunk, RemoveLabelIds = new[] { "INBOX" } }, "me").ExecuteAsync();
    }

    /// <summary>Undoes an archive: puts back the inbox label on the messages that had it.</summary>
    public async Task RestoreToInboxAsync(IEnumerable<MailThread> threads)
    {
        var ids = threads.SelectMany(t => t.Messages.Any(m => m.InInbox) ? t.Messages.Where(m => m.InInbox) : t.Messages)
            .Select(m => m.Id).Where(id => id.Length > 0).ToList();
        if (ids.Count == 0) return;
        var gmail = await GetServiceAsync(CancellationToken.None);
        foreach (var chunk in ids.Chunk(1000)) // Gmail's limit per request
            await gmail.Users.Messages.BatchModify(new BatchModifyMessagesRequest { Ids = chunk, AddLabelIds = new[] { "INBOX" } }, "me").ExecuteAsync();
    }

    /// <summary>Undoes a move to the trash. Gmail doesn't put the conversation back in the inbox by itself.</summary>
    public async Task UntrashAsync(MailThread thread, bool toInbox)
    {
        var gmail = await GetServiceAsync(CancellationToken.None);
        await gmail.Users.Threads.Untrash("me", thread.Id).ExecuteAsync();
        if (toInbox) await RestoreToInboxAsync(new[] { thread });
    }

    /// <summary>Undoes <see cref="MoveToInboxAsync"/>: back to the archive, trash or spam, and muted again if it was.</summary>
    public async Task UndoMoveToInboxAsync(string threadId, bool wasInInbox, bool wasMuted, bool wasInTrash, bool wasInSpam)
    {
        if (!wasInInbox) await ModifyAsync(threadId, wasInSpam ? "SPAM" : null, "INBOX");
        if (wasInTrash) await TrashAsync(threadId);
        if (wasMuted) await ModifyAsync(threadId, MutedLabel, null);
    }

    public Task SetStarredAsync(string threadId, bool starred) => starred ? ModifyAsync(threadId, "STARRED", null) : ModifyAsync(threadId, null, "STARRED");
    public Task SetUnreadAsync(string threadId, bool unread) => unread ? ModifyAsync(threadId, "UNREAD", null) : ModifyAsync(threadId, null, "UNREAD");

    public async Task TrashAsync(string threadId)
    {
        var gmail = await GetServiceAsync(CancellationToken.None);
        await gmail.Users.Threads.Trash("me", threadId).ExecuteAsync();
    }

    async Task ModifyAsync(string threadId, string? add, string? remove)
    {
        var gmail = await GetServiceAsync(CancellationToken.None);
        var body = new ModifyThreadRequest
        {
            AddLabelIds = add is null ? null : new[] { add },
            RemoveLabelIds = remove is null ? null : new[] { remove },
        };
        await gmail.Users.Threads.Modify(body, "me", threadId).ExecuteAsync();
    }

    // ---- People, for recipient suggestions ----

    /// <summary>Gmail's "other contacts" (everyone you've emailed) plus your saved Google contacts.</summary>
    public async Task<List<Person>> LoadGoogleContactsAsync(CancellationToken ct)
    {
        await GetServiceAsync(ct);
        var people = new PeopleServiceService(Initializer(credential!));
        var result = new List<Person>();

        string? token = null;
        do
        {
            var request = people.OtherContacts.List();
            request.ReadMask = "names,emailAddresses";
            request.PageSize = 1000;
            request.PageToken = token;
            var page = await request.ExecuteAsync(ct);
            foreach (var p in page.OtherContacts ?? new List<Google.Apis.PeopleService.v1.Data.Person>()) AddPerson(p, result);
            token = page.NextPageToken;
        } while (token is not null);

        do
        {
            var request = people.People.Connections.List("people/me");
            request.PersonFields = "names,emailAddresses";
            request.PageSize = 1000;
            request.PageToken = token;
            var page = await request.ExecuteAsync(ct);
            foreach (var p in page.Connections ?? new List<Google.Apis.PeopleService.v1.Data.Person>()) AddPerson(p, result);
            token = page.NextPageToken;
        } while (token is not null);

        return result;
    }

    static void AddPerson(Google.Apis.PeopleService.v1.Data.Person p, List<Person> into)
    {
        var name = p.Names?.FirstOrDefault()?.DisplayName;
        foreach (var email in p.EmailAddresses ?? new List<Google.Apis.PeopleService.v1.Data.EmailAddress>())
            if (!string.IsNullOrWhiteSpace(email.Value))
                into.Add(new Person(string.IsNullOrWhiteSpace(name) ? email.Value : name, email.Value));
    }

    /// <summary>Who you've sent mail to recently: the To and Cc of your latest sent messages.</summary>
    public async Task<List<(List<Person> Recipients, DateTime Date)>> ScanSentAsync(int maxMessages, CancellationToken ct)
    {
        var gmail = await GetServiceAsync(ct);
        var list = gmail.Users.Messages.List("me");
        list.Q = "in:sent";
        list.MaxResults = maxMessages;
        var ids = (await list.ExecuteAsync(ct)).Messages?.Select(m => m.Id).ToList() ?? new();

        using var gate = new SemaphoreSlim(4);
        var results = await Task.WhenAll(ids.Select(async id =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var get = gmail.Users.Messages.Get("me", id);
                get.Format = UsersResource.MessagesResource.GetRequest.FormatEnum.Metadata;
                get.MetadataHeaders = new Google.Apis.Util.Repeatable<string>(new[] { "To", "Cc" });
                var m = await get.ExecuteAsync(ct);
                string H(string name) => m.Payload?.Headers?.FirstOrDefault(h => h.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value ?? "";
                var date = m.InternalDate is long ms ? DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime : DateTime.Now;
                return (GmailParser.ParseAddresses(H("To")).Concat(GmailParser.ParseAddresses(H("Cc"))).ToList(), date);
            }
            finally { gate.Release(); }
        }));
        return results.ToList();
    }
}
