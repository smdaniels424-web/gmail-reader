namespace GmailReader.Gmail;

/// <summary>Saves attachments into the download folder chosen in settings, never overwriting existing files.</summary>
public static class AttachmentSaver
{
    public static async Task<string> SaveAsync(GmailAccount gmail, IReadOnlyList<(EmailMessage Message, AttachmentInfo Attachment)> items, CancellationToken ct)
    {
        var folder = Directory.CreateDirectory(AppSettings.Current.DownloadFolder).FullName;
        foreach (var (message, attachment) in items)
        {
            var data = await gmail.DownloadAttachmentAsync(message.Id, attachment, ct);
            await File.WriteAllBytesAsync(UniquePath(folder, SafeFileName(attachment.FileName)), data, ct);
        }
        return folder;
    }

    public static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        return safe.Length == 0 ? "attachment" : safe;
    }

    /// <summary>"Report.pdf", then "Report (2).pdf", "Report (3).pdf" and so on.</summary>
    public static string UniquePath(string folder, string fileName)
    {
        var path = Path.Combine(folder, fileName);
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (int n = 2; File.Exists(path); n++)
            path = Path.Combine(folder, $"{stem} ({n}){extension}");
        return path;
    }
}
