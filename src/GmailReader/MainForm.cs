using GmailReader.Compose;
using GmailReader.Contacts;
using GmailReader.Gmail;
using GmailReader.Nvda;
using GmailReader.Text;

namespace GmailReader;

/// <summary>
/// The main window: nothing but a list. Each account has its own inbox list; one more list shows
/// search results, another the open thread, and another the home screen (the accounts and Settings,
/// reached with Escape from an inbox). Switching lists moves focus, so NVDA announces the
/// list name ("Work inbox, 3 unread") followed by the selected item.
/// </summary>
public sealed partial class MainForm : Form
{
    const int PageSize = 50;

    sealed class SearchState
    {
        public required Account Account { get; init; }
        public required string Query { get; init; }
        public List<MailThread> Threads { get; set; } = new();
        public string? NextPageToken { get; set; }
    }

    readonly bool sampleMode;
    readonly List<Account> accounts = new();
    readonly List<ListBox> inboxLists = new();
    readonly ListBox searchList;
    readonly ListBox threadList;
    readonly ListBox homeList;
    readonly System.Windows.Forms.Timer checkTimer = new();
    ContactIndex contacts = ContactIndex.Load();
    int current;
    bool atHome;
    SearchState? search;
    MailThread? openThread;
    bool loadingMore;
    /// <summary>The latest undo on its way to Gmail. Later changes wait for it, so they can't arrive first.</summary>
    Task lastUndo = Task.CompletedTask;

    public MainForm(bool sampleMode)
    {
        this.sampleMode = sampleMode;
        Text = "Gmail Reader";
        Size = new Size(1000, 650);
        StartPosition = FormStartPosition.CenterScreen;

        windowMenu = CreateWindowMenu();
        threadList = CreateList();
        searchList = CreateList();
        homeList = CreateHomeList();
        LoadAccounts();

        checkTimer.Tick += (_, _) =>
        {
            foreach (var account in accounts) _ = RefreshAsync(account, announceNew: AppSettings.Current.AnnounceNewMail && Visible, announceResult: false);
        };
        ApplyCheckInterval();
        if (!sampleMode) SetUpTray();

        Shown += (_, _) =>
        {
            ShowInbox(0);
            _ = InitialLoadAsync();
            if (!sampleMode) CreateDesktopShortcutOnce();
        };
    }

    // ---- Opening from anywhere ----

    protected override void WndProc(ref Message m)
    {
        // A second copy, started from the desktop shortcut or its key, asks this one to come forward.
        if (m.Msg == Program.ShowMessage && !sampleMode)
        {
            BringToFront();
            return;
        }
        // "GmailReader.exe --quit": Alt+F4 would only hide the window.
        if (m.Msg == Program.QuitMessage && !sampleMode)
        {
            BeginInvoke(Quit);
            return;
        }
        base.WndProc(ref m);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr hWnd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);

    /// <summary>Shows the window again if it was hidden, restores it and focuses it, or the compose or settings window open on top of it.</summary>
    new void BringToFront()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (!Visible)
        {
            Show();
            ActiveList.Focus(); // a list that came up while the window was hidden couldn't take focus then
        }
        var target = GetLastActivePopup(Handle);
        SetForegroundWindow(target == IntPtr.Zero ? Handle : target);
    }

    void CreateDesktopShortcutOnce()
    {
        var settings = AppSettings.Current;
        if (settings.DesktopShortcutCreated) return;
        try
        {
            if (!File.Exists(DesktopShortcut.FilePath)) DesktopShortcut.Save(settings.OpenAppHotkey);
            settings.DesktopShortcutCreated = true;
            settings.Save();
        }
        catch (Exception) { } // try again next time
    }

    Account? Account => accounts.Count > 0 ? accounts[current] : null;

    ListBox ActiveList => atHome ? homeList : openThread is not null ? threadList : search is not null ? searchList : inboxLists[current];

    /// <summary>The conversations behind the current inbox or search list.</summary>
    List<MailThread> ThreadSource => search?.Threads ?? Account?.Threads ?? new();
    ListBox ThreadSourceList => search is not null ? searchList : inboxLists[current];

    IReadOnlyCollection<string> MyEmails => accounts.Select(a => a.Me.Email).ToList();

    void ApplyCheckInterval()
    {
        checkTimer.Interval = Math.Max(1, AppSettings.Current.CheckEveryMinutes) * 60_000;
        checkTimer.Enabled = !sampleMode;
    }

    void LoadAccounts()
    {
        var previous = accounts.Where(a => a.Gmail is not null).ToDictionary(a => a.Gmail!.Info.Id);
        accounts.Clear();
        if (sampleMode)
        {
            accounts.AddRange(SampleData.Create());
        }
        else
        {
            foreach (var info in AccountStore.Load())
            {
                // Keep already-loaded mail unless the inbox view changed.
                if (previous.TryGetValue(info.Id, out var existing) && existing.Gmail!.Info.WholeInbox == info.WholeInbox)
                {
                    existing.Name = info.Name;
                    accounts.Add(existing);
                    continue;
                }
                accounts.Add(new Account
                {
                    Name = info.Name,
                    Me = new Person(info.DisplayName, info.Email),
                    Gmail = new GmailAccount(info),
                    State = LoadState.NotLoaded,
                });
            }
        }

        foreach (var list in inboxLists) { Controls.Remove(list); list.Dispose(); }
        inboxLists.Clear();
        // With no accounts there is still one list, holding the "link an account" message.
        for (int i = 0; i < Math.Max(accounts.Count, 1); i++) inboxLists.Add(CreateList());
        current = Math.Clamp(current, 0, inboxLists.Count - 1);
    }

    ListBox CreateList()
    {
        var list = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            Font = new Font("Segoe UI", 11f),
            Visible = false,
        };
        list.KeyDown += List_KeyDown;
        list.KeyPress += List_KeyPress;
        list.DoubleClick += (_, _) => OpenSelected();
        list.ContextMenuStrip = windowMenu;
        Controls.Add(list);
        return list;
    }

    /// <summary>The home list has its own keys: only Enter. The mail letters (e for archive and so on) mustn't reach a hidden inbox.</summary>
    ListBox CreateHomeList()
    {
        var list = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            Font = new Font("Segoe UI", 11f),
            Visible = false,
            AccessibleName = "Home",
        };
        list.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || e.Modifiers != Keys.None) return;
            OpenHomeItem();
            e.Handled = e.SuppressKeyPress = true;
        };
        list.DoubleClick += (_, _) => OpenHomeItem();
        list.ContextMenuStrip = windowMenu;
        Controls.Add(list);
        return list;
    }

    static void Say(Control source, string text) => Announcer.Say(source, text);

    // ---- Views ----

    void ShowInbox(int index, string? selectThreadId = null, int? selectIndex = null)
    {
        current = index;
        atHome = false;
        openThread = null;
        search = null;
        var list = inboxLists[index];
        FillInbox(list, Account, IndexFor(Account?.Threads, selectThreadId) ?? selectIndex ?? Math.Max(list.SelectedIndex, 0));
        Text = Account is null ? "Gmail Reader" : $"{Account.Name} inbox, {Account.UnreadCount} unread - Gmail Reader";
        SwitchTo(list);
    }

    static int? IndexFor(List<MailThread>? threads, string? id)
    {
        if (threads is null || id is null) return null;
        int i = threads.FindIndex(t => t.Id == id);
        return i >= 0 ? i : null;
    }

    static void FillInbox(ListBox list, Account? account, int selectIndex)
    {
        string? placeholder = account is null
            ? "No Gmail accounts linked yet. Press Control+comma to open settings and link one."
            : account.Threads.Count > 0 ? null
            : account.State switch
            {
                LoadState.NotLoaded or LoadState.Loading => "Loading mail...",
                LoadState.Failed => $"Couldn't load mail. {account.Error} Press Control+R to try again.",
                _ => "No conversations in this inbox.",
            };
        FillThreads(list, account?.Threads ?? new(), account?.Me, placeholder, selectIndex);
        list.AccessibleName = account is null ? "Gmail Reader" : $"{account.Name} inbox, {account.UnreadCount} unread";
    }

    static void FillThreads(ListBox list, List<MailThread> threads, Person? me, string? placeholder, int selectIndex)
    {
        list.BeginUpdate();
        list.Items.Clear();
        if (placeholder is not null) list.Items.Add(placeholder);
        else foreach (var thread in threads) list.Items.Add(ItemText.ForThread(thread, me!));
        list.EndUpdate();
        list.SelectedIndex = Math.Clamp(selectIndex, 0, list.Items.Count - 1);
    }

    void ShowSearch(int selectIndex)
    {
        openThread = null;
        var s = search!;
        FillThreads(searchList, s.Threads, s.Account.Me, s.Threads.Count == 0 ? "Nothing found. Press Escape to go back to the inbox." : null, selectIndex);
        string count = ItemText.Count(s.Threads.Count, "conversation") + (s.NextPageToken is null ? "" : " or more");
        searchList.AccessibleName = $"Search results for {s.Query}, {count}";
        Text = $"Search: {s.Query} - {s.Account.Name} - Gmail Reader";
        SwitchTo(searchList);
    }

    void ShowThread(MailThread thread, int? selectIndex = null)
    {
        var account = Account!;
        if (thread.Unread)
        {
            SetUnreadEverywhere(thread.Id, false);
            _ = Sync(account, g => g.SetUnreadAsync(thread.Id, false), "Couldn't mark as read.");
        }
        openThread = thread;
        threadList.BeginUpdate();
        threadList.Items.Clear();
        foreach (var message in thread.Messages) threadList.Items.Add(ItemText.ForMessage(message, account.Me));
        threadList.EndUpdate();
        var subject = ItemText.SubjectOrPlaceholder(thread.Subject);
        threadList.AccessibleName = $"{subject}, {ItemText.Count(thread.Messages.Count, "message")}";
        threadList.SelectedIndex = Math.Clamp(selectIndex ?? threadList.Items.Count - 1, 0, threadList.Items.Count - 1); // newest message
        Text = $"{subject} - {account.Name} - Gmail Reader";
        SwitchTo(threadList);
    }

    void SwitchTo(ListBox list)
    {
        list.Visible = true;
        list.Focus();
        foreach (Control c in Controls)
            if (c != list) c.Visible = false;
    }

    void OpenSelected()
    {
        if (openThread is null)
        {
            if (SelectedThread is { } thread) ShowThread(thread);
            return;
        }
        int i = threadList.SelectedIndex;
        if (i < 0) return;
        var thread_ = openThread;
        var message = thread_.Messages[i];
        using var form = new MessageForm(message, thread_.Subject,
            (action, source) => Perform(action, thread_, message, wholeThread: false, source),
            (attachment, source) => _ = DownloadAsync(new List<(EmailMessage, AttachmentInfo)> { (message, attachment) }, source));
        form.ShowDialog(this);
    }

    void GoBack()
    {
        if (openThread is not null)
        {
            var id = openThread.Id;
            if (search is not null)
                ShowSearch(IndexFor(search.Threads, id) ?? 0);
            else
                ShowInbox(current, id);
            return;
        }
        if (search is not null) ShowInbox(current);
        else if (!atHome) ShowHome(current);
    }

    void SwitchAccount(int index)
    {
        if (index < 0 || index >= accounts.Count)
        {
            Say(accounts.Count == 0 ? "No accounts linked yet." : $"There is no account {index + 1}.");
            return;
        }
        if (Account is { } account && index == current && IsShowingInbox(account))
        {
            Say($"Already in {Account!.Name}.");
            return;
        }
        ShowInbox(index);
    }

    /// <summary>Redraws an account's inbox list, keeping the selection on the same thread when one is given.</summary>
    void RedrawInbox(Account account, string? selectThreadId = null)
    {
        int index = accounts.IndexOf(account);
        if (index < 0) return;
        var list = inboxLists[index];
        FillInbox(list, account, IndexFor(account.Threads, selectThreadId) ?? Math.Max(list.SelectedIndex, 0));
        if (IsShowingInbox(account))
            Text = $"{account.Name} inbox, {account.UnreadCount} unread - Gmail Reader";
        if (atHome && index < homeList.Items.Count - 1)
        {
            int selected = homeList.SelectedIndex;
            homeList.Items[index] = HomeText(account);
            homeList.SelectedIndex = selected;
        }
    }

    bool IsShowingInbox(Account account) => Account == account && openThread is null && search is null && !atHome;

    // ---- Home ----

    /// <summary>The home screen: each account's inbox, then Settings. Escape in an inbox comes here; Enter goes to the item.</summary>
    void ShowHome(int selectIndex)
    {
        atHome = true;
        openThread = null;
        search = null;
        homeList.BeginUpdate();
        homeList.Items.Clear();
        foreach (var account in accounts) homeList.Items.Add(HomeText(account));
        homeList.Items.Add("Settings");
        homeList.EndUpdate();
        homeList.SelectedIndex = Math.Clamp(selectIndex, 0, homeList.Items.Count - 1);
        Text = "Home - Gmail Reader";
        SwitchTo(homeList);
    }

    static string HomeText(Account account) => account.Threads.Count > 0 ? $"{account.Name} inbox, {account.UnreadCount} unread"
        : account.State switch
        {
            LoadState.NotLoaded or LoadState.Loading => $"{account.Name} inbox, loading",
            LoadState.Failed => $"{account.Name} inbox, couldn't load mail",
            _ => $"{account.Name} inbox, empty",
        };

    void OpenHomeItem()
    {
        int i = homeList.SelectedIndex;
        if (i < 0) return;
        if (i < accounts.Count) ShowInbox(i);
        else OpenSettings();
    }

    // ---- Loading ----

    async Task InitialLoadAsync()
    {
        await Task.WhenAll(accounts.ToList().Select(a => RefreshAsync(a, announceNew: false, announceResult: false)));

        // Gmail allows each account only so many requests a minute, so the recipient list is rebuilt
        // at most once a day, and not in the same minute as loading the inboxes.
        if (ContactIndex.LastBuilt is { } built && DateTime.Now - built < TimeSpan.FromDays(1) && contacts.Count > 0) return;
        await Task.Delay(TimeSpan.FromMinutes(2));
        await BuildContactsAsync();
    }

    static string Signature(List<MailThread> threads) =>
        string.Join("|", threads.Select(t => $"{t.Id}:{t.Messages.Count}:{t.Unread}:{t.Starred}"));

    /// <summary>Reloads the newest page of an account's inbox. Only redraws the list if something changed.</summary>
    async Task RefreshAsync(Account account, bool announceNew, bool announceResult)
    {
        if (account.Gmail is null)
        {
            if (announceResult) Say("No new mail. This is sample data.");
            return;
        }
        if (account.State == LoadState.Loading) return;

        bool firstLoad = account.State != LoadState.Loaded;
        var before = account.Threads.Select(t => t.Id).ToHashSet();
        account.State = LoadState.Loading;
        if (account.Threads.Count == 0) RedrawInbox(account);
        try
        {
            var page = await account.Gmail.LoadThreadsAsync(account.Gmail.InboxQuery, PageSize, null, CancellationToken.None);
            var threads = page.Threads;

            // Your unanswered sent messages, mixed into the inbox by date as reminders.
            var settings = AppSettings.Current;
            if (settings.ShowAwaitingReply)
            {
                var awaiting = await account.Gmail.LoadAwaitingReplyAsync(settings.AwaitingReplyDays, CancellationToken.None);
                var ids = threads.Select(t => t.Id).ToHashSet();
                foreach (var t in awaiting.Where(t => !DismissedThreads.Contains(t.Id) && ids.Add(t.Id)))
                {
                    // Keep Gmail's own inbox order; slot each reminder in before the first older conversation.
                    t.AwaitingReply = true;
                    int at = threads.FindIndex(x => !x.AwaitingReply && x.Latest.Date < t.Latest.Date);
                    threads.Insert(at < 0 ? threads.Count : at, t);
                }
            }
            string? selectedId = SelectedThreadId(account);

            // Keep older conversations loaded with "load more" below the fresh first page.
            var token = page.NextPageToken;
            if (account.Threads.Count > PageSize)
            {
                var ids = threads.Select(t => t.Id).ToHashSet();
                threads.AddRange(account.Threads.Skip(PageSize).Where(t => ids.Add(t.Id)));
                token = account.NextPageToken;
            }

            bool changed = firstLoad || Signature(threads) != Signature(account.Threads);
            account.Threads = threads;
            account.NextPageToken = token;
            account.State = LoadState.Loaded;
            account.Error = null;

            int newCount = threads.Count(t => !before.Contains(t.Id) && t.Unread && !t.AwaitingReply);
            if (announceResult)
                Say(newCount == 0 ? $"{account.Name} is up to date." : $"{ItemText.Count(newCount, "new conversation")} in {account.Name}.");
            else if (announceNew && !firstLoad && newCount > 0)
                Say($"{ItemText.Count(newCount, "new conversation")} in {account.Name}.");

            if (changed && (Account != account || IsShowingInbox(account) || atHome)) RedrawInbox(account, selectedId);
            UpdateOpenThread(account);
        }
        catch (Exception ex) when (SlowDown.IsRateLimit(ex))
        {
            // Gmail asked us to slow down. Wait a minute and try again quietly.
            account.State = account.Threads.Count > 0 ? LoadState.Loaded : LoadState.Failed;
            account.Error = "Gmail asked Gmail Reader to slow down. Trying again in a minute.";
            if (announceResult) Say($"{account.Name}: {account.Error}");
            if (account.Threads.Count == 0) RedrawInbox(account);
            await Task.Delay(SlowDown.Wait);
            await RefreshAsync(account, announceNew, announceResult: false);
        }
        catch (Exception ex)
        {
            account.State = account.Threads.Count > 0 ? LoadState.Loaded : LoadState.Failed;
            account.Error = ex.Message;
            if (announceResult) Say($"Couldn't check {account.Name}. {ex.Message}");
            if (account.Threads.Count == 0) RedrawInbox(account);
        }
    }

    /// <summary>If the open thread got a new message (like a reply you just sent), shows it.</summary>
    void UpdateOpenThread(Account account)
    {
        if (openThread is null || Account != account) return;
        var updated = account.Threads.FirstOrDefault(t => t.Id == openThread.Id);
        if (updated is null || updated.Messages.Count == openThread.Messages.Count) return;
        ShowThread(updated, updated.Messages.Count - 1);
    }

    string? SelectedThreadId(Account account)
    {
        int index = accounts.IndexOf(account);
        if (index < 0) return null;
        int i = inboxLists[index].SelectedIndex;
        return i >= 0 && i < account.Threads.Count ? account.Threads[i].Id : null;
    }

    /// <summary>Down arrow on the last conversation loads the next page of older ones.</summary>
    async Task LoadMoreAsync()
    {
        if (loadingMore || Account is not { Gmail: { } gmail } account) return;
        var s = search;
        string? token = s is not null ? s.NextPageToken : account.NextPageToken;
        if (token is null)
        {
            Say(s is not null ? "End of search results." : "End of inbox.");
            return;
        }

        loadingMore = true;
        Say("Loading more");
        try
        {
            var page = await gmail.LoadThreadsAsync(s?.Query ?? gmail.InboxQuery, PageSize, token, CancellationToken.None);
            var target = s?.Threads ?? account.Threads;
            int firstNew = target.Count;
            var known = target.Select(t => t.Id).ToHashSet();
            target.AddRange(page.Threads.Where(t => known.Add(t.Id)));
            if (s is not null) s.NextPageToken = page.NextPageToken;
            else account.NextPageToken = page.NextPageToken;

            if (atHome || openThread is not null || search != s || Account != account) return;
            if (s is not null) ShowSearch(firstNew);
            else ShowInbox(current, selectIndex: firstNew);
        }
        catch (Exception ex)
        {
            Say($"Couldn't load more. {ex.Message}");
        }
        finally
        {
            loadingMore = false;
        }
    }

    async void StartSearch()
    {
        if (Account is not { } account) return;
        if (account.Gmail is null) { Say("Search isn't available with sample data."); return; }
        var query = InputForm.Ask(this, $"Search {account.Name}",
            $"Search {account.Name}. Type words to find, or Gmail search terms like from:jane, has:attachment or older_than:1y.",
            search?.Query ?? "");
        if (query is null) { ActiveList.Focus(); return; }

        Say($"Searching for {query}");
        try
        {
            var page = await account.Gmail.LoadThreadsAsync(query, PageSize, null, CancellationToken.None);
            if (Account != account || atHome) return;
            search = new SearchState { Account = account, Query = query, Threads = page.Threads, NextPageToken = page.NextPageToken };
            ShowSearch(0);
        }
        catch (Exception ex)
        {
            Say($"Search didn't work. {ex.Message}");
        }
    }

    /// <summary>Builds the recipient suggestions from Google contacts, recent sent mail and the inboxes.</summary>
    async Task BuildContactsAsync()
    {
        var fresh = new ContactIndex();
        foreach (var account in accounts.Where(a => a.Gmail is not null).ToList())
        {
            try
            {
                foreach (var person in await account.Gmail!.LoadGoogleContactsAsync(CancellationToken.None)) fresh.AddGoogleContact(person);
            }
            catch { /* Contacts are a bonus; suggestions still work from mail history. */ }
            try
            {
                foreach (var (recipients, date) in await account.Gmail!.ScanSentAsync(150, CancellationToken.None))
                    foreach (var person in recipients) fresh.AddSent(person, date);
            }
            catch { }
            fresh.AddThreads(account.Threads, MyEmails, includeSent: false);
        }
        if (fresh.Count == 0) return;
        contacts = fresh;
        try { contacts.Save(); } catch (IOException) { }
    }

    /// <summary>Sends a change to Gmail in the background; if it fails, says so and reloads.</summary>
    Task Sync(Account account, Func<GmailAccount, Task> call, string failure) => SyncAfter(lastUndo, account, call, failure);

    async Task SyncAfter(Task earlier, Account account, Func<GmailAccount, Task> call, string failure)
    {
        if (account.Gmail is null) return;
        await earlier; // never fails: it's one of these, or done
        try { await call(account.Gmail); }
        catch (Exception ex)
        {
            Say($"{failure} {ex.Message}");
            _ = RefreshAsync(account, announceNew: false, announceResult: false);
        }
    }

    // ---- Settings ----

    void OpenSettings()
    {
        if (sampleMode)
        {
            Say("Settings aren't available with sample data.");
            return;
        }
        using var form = new SettingsForm();
        form.ShowDialog(this);
        ApplyCheckInterval();
        if (!form.AccountsChanged && !form.DisplayChanged && !form.MailChanged) { ActiveList.Focus(); return; }

        LoadAccounts();
        if (atHome) ShowHome(accounts.Count); // back on Settings
        else ShowInbox(current);
        foreach (var account in accounts.Where(a => form.MailChanged || a.State == LoadState.NotLoaded))
            _ = RefreshAsync(account, announceNew: false, announceResult: false);
    }

    void OpenKeyList()
    {
        using var form = new KeysForm(AppSettings.Current.OpenAppHotkey);
        form.ShowDialog(this);
        ActiveList.Focus();
    }

    // ---- Keyboard ----

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        int count = Math.Max(accounts.Count, 1);
        if (keyData == (Keys.Alt | Keys.Left)) { SwitchAccount((current - 1 + count) % count); return true; }
        if (keyData == (Keys.Alt | Keys.Right)) { SwitchAccount((current + 1) % count); return true; }
        if (keyData >= (Keys.Control | Keys.D1) && keyData <= (Keys.Control | Keys.D9))
        {
            SwitchAccount((keyData & Keys.KeyCode) - Keys.D1);
            return true;
        }
        if (keyData == (Keys.Control | Keys.Oemcomma)) { OpenSettings(); return true; }
        if (keyData == Keys.F1) { OpenKeyList(); return true; }
        if (keyData == (Keys.Control | Keys.Z)) { UndoLast(); return true; }
        if (keyData is (Keys.Control | Keys.R) or Keys.F5) // as in Chrome
        {
            if (Account is { } account)
            {
                Say($"Checking {account.Name}.");
                _ = RefreshAsync(account, announceNew: false, announceResult: true);
            }
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void List_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Modifiers != Keys.None) return;
        switch (e.KeyCode)
        {
            case Keys.Enter: OpenSelected(); break;
            case Keys.Escape or Keys.Back: GoBack(); break;
            case Keys.Down when AtEndOfThreadList(): _ = LoadMoreAsync(); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }

    bool AtEndOfThreadList() =>
        openThread is null && ThreadSource.Count > 0 && ActiveList.SelectedIndex == ActiveList.Items.Count - 1;

    void List_KeyPress(object? sender, KeyPressEventArgs e)
    {
        // Always handled: stops the list jumping to items by first letter.
        e.Handled = true;
        switch (e.KeyChar)
        {
            case 'j': if (AtEndOfThreadList()) _ = LoadMoreAsync(); else MoveSelection(1); break;
            case 'k': MoveSelection(-1); break;
            case 'u': GoBack(); break;
            case 'c': if (Account is { } a) OpenCompose(Draft.New(a), this); break;
            case 'r': PerformOnSelection(MailAction.Reply); break;
            case 'a': PerformOnSelection(MailAction.ReplyAll); break;
            case 'f': PerformOnSelection(MailAction.Forward); break;
            case 'd': PerformOnSelection(MailAction.DownloadAttachments); break;
            case 'p': PerformOnSelection(MailAction.Print); break;
            case 'l': if (openThread is not null) PerformOnSelection(MailAction.Links); break; // one message's links, so only in a conversation
            case 'e':
                if (SelectedThread is { AwaitingReply: true } reminder)
                {
                    // Sent mail isn't in Gmail's inbox, so there's nothing to archive; just stop showing it.
                    DismissedThreads.Add(reminder.Id);
                    RemoveThread("Removed reminder", (_, _) => Task.CompletedTask,
                        "Reminder put back", (_, _, _) => Task.CompletedTask, () => DismissedThreads.Remove(reminder.Id));
                }
                else RemoveThread("Archived", (g, id) => g.ArchiveAsync(id),
                    "Archive undone", (g, thread, wasInInbox) => wasInInbox ? g.RestoreToInboxAsync(new[] { thread }) : Task.CompletedTask);
                break;
            case 'E': ArchiveAllFromSender(); break;
            case 'i': MoveToInbox(); break;
            case '#': RemoveThread("Moved to trash", (g, id) => g.TrashAsync(id),
                "Trash undone", (g, thread, wasInInbox) => g.UntrashAsync(thread, wasInInbox)); break;
            case 's': ToggleStar(); break;
            case 'I': SetUnread(false); break;
            case 'U': SetUnread(true); break;
            case '/': StartSearch(); break;
        }
    }

    void MoveSelection(int delta)
    {
        var list = ActiveList;
        if (list.Items.Count == 0) return;
        list.SelectedIndex = Math.Clamp(list.SelectedIndex + delta, 0, list.Items.Count - 1);
    }

    // ---- Actions ----

    MailThread? SelectedThread
    {
        get
        {
            if (openThread is not null) return openThread;
            int i = ThreadSourceList.SelectedIndex;
            var source = ThreadSource;
            return i >= 0 && i < source.Count ? source[i] : null;
        }
    }

    void PerformOnSelection(MailAction action)
    {
        var thread = SelectedThread;
        if (thread is null) return;
        if (openThread is null)
            Perform(action, thread, thread.Latest, wholeThread: true, ActiveList); // inbox: the latest message, or the whole thread for downloads
        else
            Perform(action, thread, openThread.Messages[threadList.SelectedIndex], wholeThread: false, ActiveList);
    }

    void Perform(MailAction action, MailThread thread, EmailMessage message, bool wholeThread, Control source)
    {
        var account = Account!;
        var owner = source.FindForm() ?? this;
        switch (action)
        {
            case MailAction.Reply: OpenCompose(Draft.Reply(account, thread, message, all: false), owner); break;
            case MailAction.ReplyAll: OpenCompose(Draft.Reply(account, thread, message, all: true), owner); break;
            case MailAction.Forward: OpenCompose(Draft.Forward(account, thread, message), owner); break;
            case MailAction.DownloadAttachments:
                var items = (wholeThread ? thread.Messages : new List<EmailMessage> { message })
                    .SelectMany(m => m.Attachments.Select(a => (m, a))).ToList();
                if (items.Count == 0) Say(source, wholeThread ? "No attachments in this thread." : "No attachments on this message.");
                else _ = DownloadAsync(items, source);
                break;
            case MailAction.Print:
                _ = PrintAsync(thread.Subject, wholeThread ? thread.Messages : new List<EmailMessage> { message }, wholeThread, source);
                break;
            case MailAction.Links:
                if (message.Links.Count == 0) { Say(source, "No links in this message."); break; }
                using (var form = new LinksForm(message.Links, message.From.Name))
                {
                    form.ShowDialog(owner);
                    if (form.Opened is { } link) Say(source, $"Opening {link}");
                }
                break;
        }
    }

    void OpenCompose(Draft draft, IWin32Window owner)
    {
        // Sample accounts can open compose to try the editor; the compose window itself refuses to send from them.
        using var form = new ComposeForm(draft, accounts, contacts);
        form.ShowDialog(owner);
        if (!form.Sent || form.SentFrom is not { } sender) return;
        Say(owner is Control c ? c : ActiveList, $"Sent from {sender.Name}.");
        _ = RefreshAsync(sender, announceNew: false, announceResult: false);
    }

    async Task DownloadAsync(List<(EmailMessage, AttachmentInfo)> items, Control source)
    {
        if (Account?.Gmail is not { } gmail) { Say(source, "Sample attachments can't be downloaded."); return; }
        string what = items.Count == 1 ? items[0].Item2.FileName : ItemText.Count(items.Count, "attachment");
        Say(source, $"Downloading {what}");
        try
        {
            var folder = await AttachmentSaver.SaveAsync(gmail, items, CancellationToken.None);
            Say(source, $"Saved {what} to {Path.GetFileName(folder)}.");
        }
        catch (Exception ex)
        {
            Say(source, $"Download failed. {ex.Message}");
        }
    }

    /// <summary>P: saves the whole conversation (in a list of conversations) or one message as a PDF in the download folder.</summary>
    async Task PrintAsync(string subject, List<EmailMessage> messages, bool wholeThread, Control source)
    {
        Say(source, "Making PDF");
        try
        {
            var folder = AppSettings.Current.DownloadFolder;
            var path = await Task.Run(() => Printing.MailPdf.Save(folder, subject, messages, wholeThread));
            Say(source, $"Saved {Path.GetFileName(path)} to {Path.GetFileName(Path.GetDirectoryName(path))}.");
        }
        catch (Exception ex)
        {
            Say(source, $"Couldn't make the PDF. {ex.Message}");
        }
    }

    /// <summary>
    /// Control+Z: takes back the latest action in this account, then the one before it, and so on.
    /// The conversation goes back where it was in the list and is selected.
    /// </summary>
    public void UndoLast()
    {
        if (atHome) { Say("Open an inbox first, then undo."); return; }
        if (Account is not { } account || !account.Undo.TryPop(out var step)) { Say("Nothing to undo."); return; }
        step.Restore();
        Say(step.Done);
        lastUndo = SyncAfter(Task.WhenAll(lastUndo, step.Sent), account, step.Call, "Couldn't undo that in Gmail.");
    }

    /// <summary>Redraws after an undo, with the conversation selected. An open conversation stays open.</summary>
    void ShowUndone(Account account, string threadId)
    {
        if (openThread is not null) RedrawInbox(account);
        else if (search is null) ShowInbox(current, threadId);
        else
        {
            RedrawInbox(account);
            ShowSearch(IndexFor(search.Threads, threadId) ?? Math.Max(searchList.SelectedIndex, 0));
        }
    }

    void RemoveThread(string announcement, Func<GmailAccount, string, Task> call,
        string undone, Func<GmailAccount, MailThread, bool, Task> undoCall, Action? undoAlso = null)
    {
        var thread = SelectedThread;
        var account = Account;
        if (thread is null || account is null) return;
        int index = Math.Max(0, ThreadSource.FindIndex(t => t.Id == thread.Id));

        // For undo: where it was in the inbox and in the search results.
        var from = search;
        bool wasInInbox = Copies(thread.Id).Any(t => t.InInbox);
        var inInbox = account.Threads.Find(t => t.Id == thread.Id);
        var inSearch = from?.Threads.Find(t => t.Id == thread.Id);
        var inboxBefore = account.Threads.Select(t => t.Id).ToList();
        var searchBefore = from?.Threads.Select(t => t.Id).ToList();

        account.Threads.RemoveAll(t => t.Id == thread.Id);
        search?.Threads.RemoveAll(t => t.Id == thread.Id);
        openThread = null;
        if (search is not null) ShowSearch(index);
        else ShowInbox(current, selectIndex: index);
        Say(announcement);
        var sent = Sync(account, g => call(g, thread.Id), $"Couldn't finish: {announcement.ToLowerInvariant()}.");
        account.Undo.Push(new UndoStep(undone, () =>
        {
            undoAlso?.Invoke();
            if (inInbox is not null) UndoStep.PutBack(account.Threads, inboxBefore, inInbox);
            if (inSearch is not null) UndoStep.PutBack(from!.Threads, searchBefore!, inSearch);
            ShowUndone(account, thread.Id);
        }, g => undoCall(g, thread, wasInInbox), sent));
    }

    /// <summary>
    /// I: brings the selected conversation back to the inbox (from archive, trash or spam) and unmutes it.
    /// Mostly for search results. Then reloads the inbox so it shows up there.
    /// </summary>
    void MoveToInbox()
    {
        var thread = SelectedThread;
        var account = Account;
        if (thread is null || account is null || thread.AwaitingReply) return;
        bool unmute = thread.Muted;
        if (thread.InInbox && !unmute) { Say("Already in the inbox."); return; }
        var (wasInInbox, wasInTrash, wasInSpam) = (thread.InInbox, thread.InTrash, thread.InSpam);
        string done = thread.InInbox ? "Unmuted" : unmute ? "Moved to inbox and unmuted" : "Moved to inbox";
        foreach (var copy in Copies(thread.Id)) { copy.InInbox = true; copy.Muted = false; copy.InTrash = copy.InSpam = false; }
        RefreshSelectedItem(thread.Id);
        Say(done);
        // The request needs to know it was in the trash, which the line above just cleared.
        var sent = MoveToInboxAsync(account, thread, wasInTrash, unmute, done);
        account.Undo.Push(new UndoStep(wasInInbox ? "Muted again" : "Move to inbox undone", () =>
        {
            if (!wasInInbox) account.Threads.RemoveAll(t => t.Id == thread.Id);
            foreach (var copy in Copies(thread.Id))
                (copy.InInbox, copy.Muted, copy.InTrash, copy.InSpam) = (wasInInbox, unmute, wasInTrash, wasInSpam);
            ShowUndone(account, thread.Id);
        }, async g =>
        {
            await g.UndoMoveToInboxAsync(thread.Id, wasInInbox, unmute, wasInTrash, wasInSpam);
            _ = RefreshAsync(account, announceNew: false, announceResult: false);
        }, sent));
    }

    async Task MoveToInboxAsync(Account account, MailThread thread, bool wasInTrash, bool unmute, string done)
    {
        if (account.Gmail is null) return;
        await lastUndo;
        try
        {
            if (!await account.Gmail.MoveToInboxAsync(thread.Id, wasInTrash, unmute))
                Say(done == "Unmuted" ? "Gmail wouldn't let Gmail Reader unmute it." : "It's in the inbox, but Gmail wouldn't let Gmail Reader unmute it.");
        }
        catch (Exception ex)
        {
            Say($"Couldn't move it to the inbox. {ex.Message}");
        }
        _ = RefreshAsync(account, announceNew: false, announceResult: false);
    }

    /// <summary>
    /// Shift+E: archives every conversation loaded in the inbox from the selected sender, with one request to Gmail.
    /// The sender is the selected message's in a conversation, otherwise the latest one from someone other than you.
    /// </summary>
    void ArchiveAllFromSender()
    {
        var account = Account;
        if (account is null || SelectedThread is not { AwaitingReply: false } selected) return;
        var sender = openThread is not null ? openThread.Messages[threadList.SelectedIndex].From : SenderOf(selected, account.Me);
        if (sender.Email.Equals(account.Me.Email, StringComparison.OrdinalIgnoreCase)) { Say("That message is from you."); return; }

        var matches = account.Threads.Where(t => !t.AwaitingReply && SenderOf(t, account.Me).Email.Equals(sender.Email, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0) { Say($"Nothing in the inbox from {sender.Name}."); return; }

        var ids = matches.Select(t => t.Id).ToHashSet();
        int index = Math.Max(0, account.Threads.FindIndex(t => ids.Contains(t.Id)));
        var before = account.Threads.Select(t => t.Id).ToList();
        account.Threads.RemoveAll(t => ids.Contains(t.Id));
        if (openThread is not null && ids.Contains(openThread.Id)) ShowInbox(current, selectIndex: index);
        else if (IsShowingInbox(account)) ShowInbox(current, selectIndex: index);
        else RedrawInbox(account);
        string what = $"{ItemText.Count(matches.Count, "conversation")} from {sender.Name}";
        Say($"Archived {what}.");
        var sent = Sync(account, g => g.ArchiveManyAsync(matches), $"Couldn't archive all {what}.");
        account.Undo.Push(new UndoStep($"Archive undone, {what}", () =>
        {
            foreach (var thread in matches) UndoStep.PutBack(account.Threads, before, thread);
            ShowUndone(account, matches[0].Id);
        }, g => g.RestoreToInboxAsync(matches), sent));
    }

    /// <summary>Who a conversation is from: the latest message's sender who isn't you.</summary>
    static Person SenderOf(MailThread thread, Person me) =>
        thread.Messages.LastOrDefault(m => !m.From.Email.Equals(me.Email, StringComparison.OrdinalIgnoreCase))?.From ?? thread.Latest.From;

    void ToggleStar()
    {
        var thread = SelectedThread;
        var account = Account;
        if (thread is null || account is null) return;
        bool starred = !thread.Starred;
        foreach (var copy in Copies(thread.Id)) copy.Starred = starred;
        RefreshSelectedItem(thread.Id);
        Say(starred ? "Starred" : "Unstarred");
        var sent = Sync(account, g => g.SetStarredAsync(thread.Id, starred), "Couldn't change the star.");
        account.Undo.Push(new UndoStep(starred ? "Star undone" : "Starred again", () =>
        {
            foreach (var copy in Copies(thread.Id)) copy.Starred = !starred;
            ShowUndone(account, thread.Id);
        }, g => g.SetStarredAsync(thread.Id, !starred), sent));
    }

    void SetUnread(bool unread)
    {
        var thread = SelectedThread;
        var account = Account;
        if (thread is null || account is null) return;
        bool changed = thread.Unread != unread;
        SetUnreadEverywhere(thread.Id, unread);
        RefreshSelectedItem(thread.Id);
        Say(unread ? "Marked unread" : "Marked read");
        var sent = Sync(account, g => g.SetUnreadAsync(thread.Id, unread), "Couldn't change read status.");
        if (!changed) return;
        account.Undo.Push(new UndoStep(unread ? "Marked read again" : "Marked unread again", () =>
        {
            SetUnreadEverywhere(thread.Id, !unread);
            ShowUndone(account, thread.Id);
        }, g => g.SetUnreadAsync(thread.Id, !unread), sent));
    }

    /// <summary>The same conversation can be loaded twice, once in the inbox and once in search results.</summary>
    IEnumerable<MailThread> Copies(string id) =>
        (Account?.Threads ?? new()).Concat(search?.Threads ?? new()).Append(openThread).OfType<MailThread>().Where(t => t.Id == id);

    void SetUnreadEverywhere(string id, bool unread)
    {
        foreach (var copy in Copies(id)) copy.Unread = unread;
    }

    void RefreshSelectedItem(string id)
    {
        var account = Account!;
        var list = ThreadSourceList;
        var source = ThreadSource;
        int i = source.FindIndex(t => t.Id == id);
        if (i < 0) return;
        list.Items[i] = ItemText.ForThread(source[i], account.Me);
        if (search is null) list.AccessibleName = $"{account.Name} inbox, {account.UnreadCount} unread";
        if (openThread is null) list.SelectedIndex = i;
    }
}
