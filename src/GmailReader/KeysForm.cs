namespace GmailReader;

/// <summary>
/// Every hot key, in two plain lists that work like the main window: the groups, and the keys in one group.
/// Enter opens a group; Escape or Backspace goes back to the groups; Escape there closes the window.
/// Switching lists moves focus, so NVDA announces the list name ("Writing a message, 15 keys") and the item.
/// </summary>
public sealed class KeysForm : Form
{
    readonly IReadOnlyList<KeyGroup> groups;
    readonly ListBox groupList, keyList;

    public KeysForm(Keys shortcutKey)
    {
        groups = KeyList.Groups(shortcutKey);
        Text = "Hot keys - Gmail Reader";
        Size = new Size(850, 550);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 11f);
        ShowInTaskbar = false;
        MinimizeBox = false;

        groupList = CreateList("Hot key groups. Press Enter to open one");
        groupList.Items.AddRange(groups.Cast<object>().ToArray());
        groupList.SelectedIndex = 0;
        keyList = CreateList("");
        keyList.Visible = false;

        ActiveControl = groupList;
    }

    ListBox CreateList(string name)
    {
        var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = name };
        list.KeyDown += List_KeyDown;
        list.DoubleClick += (_, _) => { if (list == groupList) OpenGroup(); };
        Controls.Add(list);
        return list;
    }

    /// <summary>The group whose keys are showing, or null when the groups are showing.</summary>
    public KeyGroup? OpenedGroup { get; private set; }

    public void OpenGroup()
    {
        if (groupList.SelectedIndex < 0) return;
        var group = groups[groupList.SelectedIndex];
        OpenedGroup = group;
        keyList.BeginUpdate();
        keyList.Items.Clear();
        keyList.Items.AddRange(group.Items.Cast<object>().ToArray());
        keyList.EndUpdate();
        keyList.SelectedIndex = 0;
        keyList.AccessibleName = group.ToString();
        Text = $"{group.Name} - Hot keys - Gmail Reader";
        SwitchTo(keyList);
    }

    public void GoBack()
    {
        if (OpenedGroup is null) { Close(); return; }
        OpenedGroup = null;
        Text = "Hot keys - Gmail Reader";
        SwitchTo(groupList);
    }

    void SwitchTo(ListBox list)
    {
        list.Visible = true;
        list.Focus();
        (list == groupList ? keyList : groupList).Visible = false;
    }

    void List_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Modifiers != Keys.None) return;
        switch (e.KeyCode)
        {
            case Keys.Enter when sender == groupList: OpenGroup(); break;
            case Keys.Enter: break; // nothing to open; don't let it close the window
            case Keys.Escape or Keys.Back: GoBack(); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }
}
