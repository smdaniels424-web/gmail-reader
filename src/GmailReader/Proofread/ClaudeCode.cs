using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GmailReader.Proofread;

/// <summary>A problem to tell the user in plain words.</summary>
public sealed class ProofreadException(string message) : Exception(message);

/// <summary>
/// Asks Claude through Claude Code (claude.exe) in print mode, so it runs on the user's Claude subscription
/// instead of a separately billed API key. Claude Code has to be signed in once with "claude auth login".
/// </summary>
public static class ClaudeCode
{
    const string Model = "opus";
    const string Effort = "low";
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    /// <summary>
    /// The standalone install first (it updates itself and keeps its path), then any on PATH,
    /// then the newest copy the Claude desktop app keeps for itself.
    /// </summary>
    public static string? FindExe()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var standalone = Path.Combine(home, ".local", "bin", "claude.exe");
        if (File.Exists(standalone)) return standalone;

        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), "claude.exe");
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException) { }
        }

        var desktopData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Claude-Data");
        if (!Directory.Exists(desktopData)) return null;
        try
        {
            return Directory.EnumerateDirectories(desktopData)
                .Select(d => Path.Combine(d, "claude-code"))
                .Where(Directory.Exists)
                .SelectMany(d => Directory.EnumerateFiles(d, "claude.exe", SearchOption.AllDirectories))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Sends the request and returns Claude's structured answer (or its plain text answer).</summary>
    public static async Task<JsonNode?> AskAsync(string systemPrompt, string request, string jsonSchema, CancellationToken ct)
    {
        var exe = FindExe() ?? throw new ProofreadException("Proofreading needs Claude Code, which wasn't found on this computer.");

        // An empty folder, so no project instructions or settings are picked up.
        var workDir = Path.Combine(Path.GetTempPath(), "GmailReader-proofread");
        Directory.CreateDirectory(workDir);

        var start = new ProcessStartInfo(exe)
        {
            WorkingDirectory = workDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var arg in new[]
        {
            "-p", "--output-format", "json",
            "--model", Model, "--effort", Effort,
            "--system-prompt", systemPrompt,
            "--json-schema", jsonSchema,
            "--tools", "",
            "--setting-sources", "",
            "--strict-mcp-config",
            "--disable-slash-commands",
            "--no-session-persistence",
        })
            start.ArgumentList.Add(arg);

        using var process = new Process { StartInfo = start };
        try { process.Start(); }
        catch (Exception e) { throw new ProofreadException($"Claude Code couldn't be started. {e.Message}"); }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.StandardInput.WriteAsync(request.AsMemory(), timeout.Token);
            process.StandardInput.Close();
            await process.WaitForExitAsync(timeout.Token);
            return ReadResult(await output, await errors);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            if (ct.IsCancellationRequested) throw;
            throw new ProofreadException("Claude took too long to answer.");
        }
    }

    /// <summary>Reads Claude Code's JSON result line.</summary>
    public static JsonNode? ReadResult(string output, string errors)
    {
        JsonNode? result = null;
        try { result = JsonNode.Parse(output.Trim()); }
        catch (JsonException) { }
        if (result is null)
            throw new ProofreadException($"Claude Code gave no answer. {FirstLine(errors)}".Trim());

        string message = result["result"] is JsonValue r && r.TryGetValue(out string? text) ? text : "";
        bool isError = result["is_error"] is JsonValue e && e.TryGetValue(out bool b) && b;
        if (isError)
        {
            if (message.Contains("login", StringComparison.OrdinalIgnoreCase) || message.Contains("log in", StringComparison.OrdinalIgnoreCase))
                throw new ProofreadException("Claude Code isn't signed in to your Claude account.");
            throw new ProofreadException($"Claude Code reported a problem: {FirstLine(message)}");
        }
        return result["structured_output"] ?? JsonValue.Create(message);
    }

    static string FirstLine(string text) => text.Trim().Split('\n')[0].Trim();
}
