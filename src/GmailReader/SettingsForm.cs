using GmailReader.Gmail;
using GmailReader.Nvda;

namespace GmailReader;

/// <summary>
/// Settings, kept small. First the linked accounts, with buttons to link, rename, remove and reorder them
/// (the order sets which account is Ctrl+1, Ctrl+2 and so on) and whether each shows only the Primary tab.
/// Then the download folder, how often to check for mail, and two reading options.
/// </summary>
public sealed class SettingsForm : Form
{
    readonly List<LinkedAccount> accounts = AccountStore.Load();
    readonly AppSettings settings = AppSettings.Current;
    readonly ListBox list;
    readonly CheckBox wholeInbox;
    readonly TextBox downloadFolder;
    bool busy;
    bool updatingCheckBox;

    public SettingsForm()
    {
        Text = "Gmail Reader settings";
        Size = new Size(760, 620);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 11f);
        ShowInTaskbar = false;
        MinimizeBox = false;
        KeyPreview = true;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10), AutoScroll = true };
        Controls.Add(layout);
        void Add(Control c, SizeType size = SizeType.AutoSize, float height = 0)
        {
            layout.Controls.Add(c);
            layout.RowStyles.Add(new RowStyle(size, height));
        }

        // Accounts
        Add(new Label { Text = "Linked accounts", AutoSize = true });
        list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, Height = 140, AccessibleName = "Linked accounts" };
        list.SelectedIndexChanged += (_, _) => UpdateAccountCheckBox();
        Add(list, SizeType.Percent, 100);

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        AddButton(buttons, "&Link Gmail account", LinkAccount);
        AddButton(buttons, "&Rename", RenameAccount);
        AddButton(buttons, "Re&move", RemoveAccount);
        AddButton(buttons, "Move &up", () => MoveAccount(-1));
        AddButton(buttons, "Move do&wn", () => MoveAccount(1));
        Add(buttons);

        wholeInbox = new CheckBox { AutoSize = true, Text = "Show this account's &whole inbox, including Promotions, Social and Updates (normally just Primary)" };
        wholeInbox.CheckedChanged += (_, _) => WholeInboxChanged();
        Add(wholeInbox);

        // Downloads
        Add(new Label { Text = "Download attachments to", AutoSize = true, Padding = new Padding(0, 12, 0, 0) });
        var folderRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        downloadFolder = new TextBox { ReadOnly = true, Width = 520, Text = settings.DownloadFolder, AccessibleName = "Download attachments to", BackColor = SystemColors.Window };
        folderRow.Controls.Add(downloadFolder);
        AddButton(folderRow, "C&hange folder", ChooseDownloadFolder);
        Add(folderRow);

        // Checking mail
        var intervalRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        intervalRow.Controls.Add(new Label { Text = "Check for new mail every", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
        var interval = new NumericUpDown { Minimum = 1, Maximum = 60, Value = Math.Clamp(settings.CheckEveryMinutes, 1, 60), Width = 70, AccessibleName = "Check for new mail every, minutes" };
        interval.ValueChanged += (_, _) => { settings.CheckEveryMinutes = (int)interval.Value; settings.Save(); };
        intervalRow.Controls.Add(interval);
        intervalRow.Controls.Add(new Label { Text = "minutes", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        Add(intervalRow);

        var announce = new CheckBox { AutoSize = true, Text = "Announce &new mail", Checked = settings.AnnounceNewMail };
        announce.CheckedChanged += (_, _) => { settings.AnnounceNewMail = announce.Checked; settings.Save(); };
        Add(announce);

        var awaitingRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        var awaiting = new CheckBox { AutoSize = true, Text = "Show my &sent messages that haven't had a reply in the inbox, for", Checked = settings.ShowAwaitingReply };
        var awaitingDays = new NumericUpDown { Minimum = 1, Maximum = 90, Value = Math.Clamp(settings.AwaitingReplyDays, 1, 90), Width = 70, AccessibleName = "Days to show sent messages awaiting a reply" };
        awaiting.CheckedChanged += (_, _) => { settings.ShowAwaitingReply = awaiting.Checked; settings.Save(); MailChanged = true; };
        awaitingDays.ValueChanged += (_, _) => { settings.AwaitingReplyDays = (int)awaitingDays.Value; settings.Save(); MailChanged = true; };
        awaitingRow.Controls.Add(awaiting);
        awaitingRow.Controls.Add(awaitingDays);
        awaitingRow.Controls.Add(new Label { Text = "days", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
        Add(awaitingRow);

        var hideQuoted = new CheckBox { AutoSize = true, Text = "In lists, hide &quoted replies and signatures", Checked = settings.HideQuotedText };
        hideQuoted.CheckedChanged += (_, _) => { settings.HideQuotedText = hideQuoted.Checked; settings.Save(); DisplayChanged = true; };
        Add(hideQuoted);

        // Opening the app from anywhere
        var useHotkey = new CheckBox { AutoSize = true, Text = "Open Gmail Reader from any program with a hot&key", Checked = settings.OpenAppHotkey != Keys.None, Padding = new Padding(0, 12, 0, 0) };
        Add(useHotkey);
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
        Add(hotkeyRow);
        void SaveHotkey(bool announce)
        {
            settings.OpenAppHotkey = useHotkey.Checked ? hotkey.Keys : Keys.None;
            settings.Save();
            DesktopShortcut.UpdateHotkey(settings.OpenAppHotkey);
            if (!announce) return;
            // While the hotkey box has focus the key stays unregistered (it's registered on leaving), so test it here.
            bool free = AppHotkey.Register(settings.OpenAppHotkey);
            if (hotkey.Focused) AppHotkey.Unregister();
            Say(settings.OpenAppHotkey == Keys.None ? "Hotkey off"
                : free ? $"Hotkey set to {hotkey.Text}"
                : $"{hotkey.Text} is already used by another program. It will still start Gmail Reader from the desktop shortcut, but try a different key.");
        }
        useHotkey.CheckedChanged += (_, _) => { hotkey.Enabled = useHotkey.Checked; SaveHotkey(announce: false); AppHotkey.Register(settings.OpenAppHotkey); };
        hotkey.KeysChanged += () => SaveHotkey(announce: true);
        hotkey.Rejected += Say;

        var close = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        AddButton(close, "&Close", Close);
        Add(close);

        FillList(0);
        ActiveControl = list;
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
        if (keyData == Keys.Escape && !busy) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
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
