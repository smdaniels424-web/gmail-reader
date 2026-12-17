using GmailReader.Gmail;

namespace GmailReader;

/// <summary>One action in an account that Control+Z can take back.</summary>
/// <param name="Done">What to say once it's undone, like "Archive undone".</param>
/// <param name="Restore">Puts the lists back on screen.</param>
/// <param name="Call">Takes the change back in Gmail.</param>
/// <param name="Sent">The original change on its way to Gmail. The undo waits for it, so the two can't arrive in the wrong order.</param>
public sealed record UndoStep(string Done, Action Restore, Func<GmailAccount, Task> Call, Task Sent)
{
    /// <summary>
    /// Puts a conversation back where it was. <paramref name="before"/> is the list's ids before it was removed.
    /// The list may have changed since (new mail), so it goes next to its old neighbours, not at its old number.
    /// </summary>
    public static void PutBack(List<MailThread> threads, List<string> before, MailThread thread)
    {
        if (threads.Any(t => t.Id == thread.Id)) return;
        int was = before.IndexOf(thread.Id);
        for (int i = was - 1; i >= 0; i--)
        {
            int at = threads.FindIndex(t => t.Id == before[i]);
            if (at >= 0) { threads.Insert(at + 1, thread); return; }
        }
        for (int i = was + 1; i < before.Count; i++)
        {
            int at = threads.FindIndex(t => t.Id == before[i]);
            if (at >= 0) { threads.Insert(at, thread); return; }
        }
        threads.Add(thread);
    }
}
