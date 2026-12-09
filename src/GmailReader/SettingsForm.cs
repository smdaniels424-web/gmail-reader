using GmailReader.Gmail;
using GmailReader.Nvda;

namespace GmailReader;

/// <summary>
/// Settings, in sections. It opens on a list of the sections; Enter opens one, Escape goes back to the list,
/// and Escape on the list closes Settings. Sections: the linked accounts (link, rename, remove, reorder, which
/// sets Ctrl+1, Ctrl+2 and so on, and Primary or whole inbox), checking for mail, the inbox and lists,
/// downloads, opening Gmail Reader (the desktop shortcut's key), and the list of every hot key.
/// </summary>
public sealed class SettingsForm : Form
{
    /// <summary>One entry in the list of sections: a page of settings, or an action like the hot key list.</summary>
    sealed class Section
    {
        public required string Name { get; init; }
        public required string Description { get; init; }
        public GroupBox? Page { get; init; }
        public Action? Open { get; init; }
        public override string ToString() => $"{Name}: {Description}";
    }

    readonly List<LinkedAccount> accounts = AccountStore.Load();
    readonly AppSettings settings = AppSettings.Current;
    readonly List<Section> sections = new();
    readonly ListBox sectionList;
    readonly ListBox list;
    readonly CheckBox wholeInbox;
    readonly TextBox downloadFolder;
    Section? openSection;
    bool busy;
    bool updatingCheckBox;

    public SettingsForm()
    {
        Text = "Settings - Gmail Reader";
        Size = new Size(760, 560);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 11f);
        ShowInTaskbar = false;
        MinimizeBox = false;
        KeyPreview = true;

        sectionList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = "Settings. Press Enter to open one" };
        sectionList.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || e.Modifiers != Keys.None) return;
            OpenSection();
            e.Handled = e.SuppressKeyPress = true;
        };
        sectionList.DoubleClick += (_, _) => OpenSection();
        Controls.Add(sectionList);

        // Accounts
        var accountsPage = AddSection("Accounts", "link, rename, remove and reorder your Gmail accounts, and choose Primary or the whole inbox");
        accountsPage.Add(new Label { Text = "Linked accounts", AutoSize = true });
        list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, Height = 140, AccessibleName = "Linked accounts" };
        list.SelectedIndexChanged += (_, _) => UpdateAccountCheckBox();
        accountsPage.Add(list, SizeType.Percent, 100);

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        AddButton(buttons, "&Link Gmail account", LinkAccount);
        AddButton(buttons, "&Rename", RenameAccount);
        AddButton(buttons, "Re&move", RemoveAccount);
        AddButton(buttons, "Move &up", () => MoveAccount(-1));
        AddButton(buttons, "Move do&wn", () => MoveAccount(1));
        accountsPage.Add(buttons);

        wholeInbox = new CheckBox { AutoSize = true, Text = "Show this account's &whole inbox, including Promotions, Social and Updates (normally just Primary)" };
        wholeInbox.CheckedChanged += (_, _) => WholeInboxChanged();
        accountsPage.Add(wholeInbox);

        // Checking mail
        var checkingPage = AddSection("Checking for new mail", "how often, and whether new mail is announced");
        var intervalRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        intervalRow.Controls.Add(new Label { Text = "Check for new mail every", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
        var interval = new NumericUpDown { Minimum = 1, Maximum = 60, Value = Math.Clamp(settings.CheckEveryMinutes, 1, 60), Width = 70, AccessibleName = "Check for new mail every, minutes" };
        interval.ValueChanged += (_, _) => { settings.CheckEveryMinutes = (int)interval.Value; settings.Save(); };
        intervalRow.Controls.Add(interval);
        intervalRow.Controls.Add(new Label { Text = "minutes", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        checkingPage.Add(intervalRow);

        var announce = new CheckBox { AutoSize = true, Text = "Announce &new mail", Checked = settings.AnnounceNewMail };
        announce.CheckedChanged += (_, _) => { settings.AnnounceNewMail = announce.Checked; settings.Save(); };
        checkingPage.Add(announce);

        // Inbox and lists
        var listsPage = AddSection("Inbox and lists", "Sent to reminders, and hiding quoted replies");
        var awaitingRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        var awaiting = new CheckBox { AutoSize = true, Text = "Show my &sent messages that haven't had a reply in the inbox, for", Checked = settings.ShowAwaitingReply };
        var awaitingDays = new NumericUpDown { Minimum = 1, Maximum = 90, Value = Math.Clamp(settings.AwaitingReplyDays, 1, 90), Width = 70, AccessibleName = "Days to show sent messages awaiting a reply" };
        awaiting.CheckedChanged += (_, _) => { settings.ShowAwaitingReply = awaiting.Checked; settings.Save(); MailChanged = true; };
        awaitingDays.ValueChanged += (_, _) => { settings.AwaitingReplyDays = (int)awaitingDays.Value; settings.Save(); MailChanged = true; };
        awaitingRow.Controls.Add(awaiting);
        awaitingRow.Controls.Add(awaitingDays);
        awaitingRow.Controls.Add(new Label { Text = "days", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        listsPage.Add(awaitingRow);

        var hideQuoted = new CheckBox { AutoSize = true, Text = "In lists, hide &quoted replies and signatures", Checked = settings.HideQuotedText };
        hideQuoted.CheckedChanged += (_, _) => { settings.HideQuotedText = hideQuoted.Checked; settings.Save(); DisplayChanged = true; };
        listsPage.Add(hideQuoted);

        // Downloads
        var downloadsPage = AddSection("Downloads", "where attachments and PDFs are saved");
        downloadsPage.Add(new Label { Text = "Save attachments and PDFs to", AutoSize = true });
        var folderRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        downloadFolder = new TextBox { ReadOnly = true, Width = 520, Text = settings.DownloadFolder, AccessibleName = "Save attachments and PDFs to", BackColor = SystemColors.Window };
        folderRow.Controls.Add(downloadFolder);
        AddButton(folderRow, "C&hange folder", ChooseDownloadFolder);
        downloadsPage.Add(folderRow);

        // Opening the app from anywhere: the desktop shortcut's key
        var openingPage = AddSection("Opening Gmail Reader", "the key that starts it or brings it forward from any program");
        var useHotkey = new CheckBox { AutoSize = true, Text = "Start Gmail Reader or bring it forward from any program with the desktop shortcut's hot&key", Checked = settings.OpenAppHotkey != Keys.None };
        openingPage.Add(useHotkey);
        var hotkeyRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        hotkeyRow.Controls.Add(new Label { Text = "Hotkey (press the keys you want)", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
        var hotkey = new HotkeyBox
        {
            Width = 260,
            Keys = settings.OpenAppHotkey == Keys.None ? AppHotkey.Default : settings.OpenAppHotkey,
            Enabled = useHotkey.Checked,
            AccessibleName = "Hotkey to open Gmail Reader. Press the keys you want",
        };
        hotkeyRow.Controls.Add(hotkey);
        openingPage.Add(hotkeyRow);
        void SaveHotkey(bool announce)
        {
            settings.OpenAppHotkey = useHotkey.Checked ? hotkey.Keys : Keys.None;
            settings.Save();
            DesktopShortcut.UpdateHotkey(settings.OpenAppHotkey);
            if (announce) Say(settings.OpenAppHotkey == Keys.None ? "Hotkey off" : $"Hotkey set to {hotkey.Text}");
        }
        useHotkey.CheckedChanged += (_, _) => { hotkey.Enabled = useHotkey.Checked; SaveHotkey(announce: false); };
        hotkey.KeysChanged += () => SaveHotkey(announce: true);
        hotkey.Rejected += Say;

        // Not a page: Enter opens the hot key list straight away.
        var keys = new Section { Name = "Hot keys", Description = "a list of every hot key, also F1 in the main window", Open = ShowKeyList };
        sections.Add(keys);
        sectionList.Items.Add(keys);

        FillList(0);
        sectionList.SelectedIndex = 0;
        ActiveControl = sectionList;
    }

    /// <summary>A page of settings, laid out top to bottom.</summary>
    sealed class PageLayout(TableLayoutPanel layout)
    {
        public void Add(Control c, SizeType size = SizeType.AutoSize, float height = 0)
        {
            layout.Controls.Add(c);
            layout.RowStyles.Add(new RowStyle(size, height));
        }
    }

    /// <summary>
    /// Adds a section to the list, with its page: a group box named after it, so NVDA says the section's name
    /// when focus moves into it.
    /// </summary>
    PageLayout AddSection(string name, string description)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(6), AutoScroll = true };
        var page = new GroupBox { Text = name, Dock = DockStyle.Fill, Padding = new Padding(8), Visible = false };
        page.Controls.Add(layout);
        Controls.Add(page);
        var section = new Section { Name = name, Description = description, Page = page };
        sections.Add(section);
        sectionList.Items.Add(section);
        return new PageLayout(layout);
    }

    void OpenSection()
    {
        if (sectionList.SelectedIndex < 0) return;
        var section = sections[sectionList.SelectedIndex];
        if (section.Open is { } open) { open(); return; }
        openSection = section;
        Text = $"{section.Name} - Settings - Gmail Reader";
        section.Page!.Visible = true;
        sectionList.Visible = false;
        // Focus the first control you could Tab to in the page.
        section.Page.SelectNextControl(null, forward: true, tabStopOnly: true, nested: true, wrap: false);
    }

    void ShowSections()
    {
        if (openSection is null) return;
        // Focus the list before hiding the page: hiding the focused control first moves focus within the page,
        // and NVDA then reads that control after the list.
        Text = "Settings - Gmail Reader";
        sectionList.Visible = true;
        sectionList.Focus();
        openSection.Page!.Visible = false;
        openSection = null;
    }

    public bool AccountsChanged { get; private set; }
    /// <summary>A setting changed that affects how lists are shown.</summary>
    public bool DisplayChanged { get; private set; }
    /// <summary>A setting changed that affects which mail is loaded, so inboxes need reloading.</summary>
    public bool MailChanged { get; private set; }

    LinkedAccount? Selected => list.SelectedIndex >= 0 && list.SelectedIndex < accounts.Count ? accounts[list.SelectedIndex] : null;

    static void AddButton(FlowLayoutPanel panel, string text, Action action)
    {
        var button = new Button { Text = text, AutoSize = true, Padding = new Padding(6, 2, 6, 2) };
        button.Click += (_, _) => action();
        panel.Controls.Add(button);
    }

    void FillList(int select)
    {
        list.BeginUpdate();
        list.Items.Clear();
        if (accounts.Count == 0)
            list.Items.Add("No accounts linked. Use the Link Gmail account button.");
        for (int i = 0; i < accounts.Count; i++)
        {
            var a = accounts[i];
            list.Items.Add(AccountText(a, i));
        }
        list.EndUpdate();
        list.SelectedIndex = Math.Clamp(select, 0, list.Items.Count - 1);
        UpdateAccountCheckBox();
    }

    static string AccountText(LinkedAccount a, int index) =>
        $"{a.Name}, {a.Email}, Control+{index + 1}, {(a.WholeInbox ? "whole inbox" : "Primary")}";

    void UpdateAccountCheckBox()
    {
        updatingCheckBox = true;
        wholeInbox.Enabled = Selected is not null;
        wholeInbox.Checked = Selected?.WholeInbox ?? false;
        updatingCheckBox = false;
    }

    void WholeInboxChanged()
    {
        if (updatingCheckBox || Selected is not { } account) return;
        account.WholeInbox = wholeInbox.Checked;
        int index = list.SelectedIndex;
        AccountStore.Save(accounts);
        AccountsChanged = true;
        // Update the list item text without moving focus off the checkbox.
        list.Items[index] = AccountText(account, index);
    }

    void SaveAndRefresh(int select)
    {
        AccountStore.Save(accounts);
        AccountsChanged = true;
        FillList(select);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && !busy)
        {
            if (openSection is not null) ShowSections();
            else Close();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void ShowKeyList()
    {
        using var form = new KeysForm(settings.OpenAppHotkey);
        form.ShowDialog(this);
    }

    void ChooseDownloadFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "Choose where attachments are saved", UseDescriptionForTitle = true, SelectedPath = settings.DownloadFolder };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        settings.DownloadFolder = dialog.SelectedPath;
        settings.Save();
        downloadFolder.Text = dialog.SelectedPath;
        Say($"Attachments will be saved to {dialog.SelectedPath}");
    }

    // ---- Account actions ----

    async void LinkAccount()
    {
        if (busy) return;
        if (!GmailAccount.HasClientSecret && !ChooseClientSecret()) return;

        busy = true;
        Say("Opening Google sign-in in your browser. Come back to this window when you're done.");
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            var linked = await GmailAccount.LinkNewAsync(timeout.Token);
            Activate();

            int existing = accounts.FindIndex(a => a.Email.Equals(linked.Info.Email, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                await linked.ForgetTokenAsync();
                list.Focus();
                list.SelectedIndex = existing;
                Say($"{linked.Info.Email} is already linked.");
                return;
            }

            var name = InputForm.Ask(this, "Account name",
                $"Linked {linked.Info.Email}. Type a short name for it, like Work or Personal. It's spoken when you switch accounts.",
                linked.Info.Email) ?? linked.Info.Email;
            linked.Info.Name = name;
            accounts.Add(linked.Info);
            SaveAndRefresh(accounts.Count - 1);
            list.Focus();
        }
        catch (OperationCanceledException)
        {
            Activate();
            Say("Sign-in took too long and was cancelled. Try Link Gmail account again.");
        }
        catch (Exception ex)
        {
            Activate();
            MessageBox.Show(this, $"Couldn't link the account.\n\n{ex.Message}", "Link Gmail account", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            busy = false;
        }
    }

    bool ChooseClientSecret()
    {
        MessageBox.Show(this,
            "First, choose the client file you downloaded from Google Cloud. Its name starts with client_secret and ends with .json. " +
            "You only need to do this once. The setup guide in the Gmail Reader folder explains how to get it.",
            "Link Gmail account", MessageBoxButtons.OK, MessageBoxIcon.Information);

        using var dialog = new OpenFileDialog
        {
            Title = "Choose the Google client file",
            Filter = "Google client file (*.json)|*.json",
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return false;
        try
        {
            GmailAccount.InstallClientSecret(dialog.FileName);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Link Gmail account", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    void RenameAccount()
    {
        if (busy || Selected is not { } account) return;
        var name = InputForm.Ask(this, "Rename account", $"New name for {account.Email}:", account.Name);
        if (name is null) { list.Focus(); return; }
        account.Name = name;
        SaveAndRefresh(list.SelectedIndex);
        list.Focus();
    }

    async void RemoveAccount()
    {
        if (busy || Selected is not { } account) return;
        var answer = MessageBox.Show(this,
            $"Remove {account.Name} ({account.Email})? Gmail Reader will sign out of it. Your mail stays in Gmail.",
            "Remove account", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) { list.Focus(); return; }

        busy = true;
        try
        {
            await new GmailAccount(account).UnlinkAsync(CancellationToken.None);
            int index = list.SelectedIndex;
            accounts.Remove(account);
            SaveAndRefresh(index);
            list.Focus();
            Say($"Removed {account.Name}.");
        }
        finally
        {
            busy = false;
        }
    }

    void MoveAccount(int delta)
    {
        if (busy || Selected is not { } account) return;
        int from = list.SelectedIndex, to = from + delta;
        if (to < 0 || to >= accounts.Count) { Say(delta < 0 ? "Already first." : "Already last."); return; }
        accounts.RemoveAt(from);
        accounts.Insert(to, account);
        SaveAndRefresh(to);
        Say($"{account.Name} is now Control+{to + 1}.");
    }

    void Say(string text) => Announcer.Say(ActiveControl ?? this, text);
}
