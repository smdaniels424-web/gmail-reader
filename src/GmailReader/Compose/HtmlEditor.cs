using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace GmailReader.Compose;

/// <summary>
/// The message body editor: an editable web page (Edge WebView2) in design mode, so NVDA treats it
/// as a document you type in and stays in focus mode.
/// NVDA understands web headings and lists, so it says "heading level 1" and shows h1, lst and
/// bullets in braille, the way it does in Word. A Windows rich edit box can't do that: NVDA only
/// reports its fonts, and its bullets aren't part of the text.
/// The page itself is editor.html; it handles the formatting keys and tells this control what to announce.
/// </summary>
public sealed class HtmlEditor : WebView2
{
    /// <summary>Where Edge keeps its working files. Tests point this somewhere else.</summary>
    public static string DataFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GmailReader", "WebView2");

    static readonly string Page = LoadPage();

    readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool loaded;

    public HtmlEditor()
    {
        AccessibleName = "Message body";
        DefaultBackgroundColor = SystemColors.Window;
    }

    /// <summary>Raised with short status text ("Bold on", "Heading 2") for the screen reader.</summary>
    public event Action<string>? Announce;
    /// <summary>Raised for compose window keys pressed in the body: "send", "attach", "bcc" or "escape".</summary>
    public event Action<string>? Command;

    /// <summary>Completes once the editor can be typed in. Faults if Edge WebView2 couldn't start.</summary>
    public Task Ready => ready.Task;

    /// <summary>Number of characters typed, kept up to date as you type.</summary>
    public int TextLength { get; private set; }

    static string LoadPage()
    {
        using var stream = typeof(HtmlEditor).Assembly.GetManifestResourceStream("GmailReader.Compose.editor.html")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!loaded && CoreWebView2 is null) _ = StartAsync();
    }

    async Task StartAsync()
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, DataFolder);
            await EnsureCoreWebView2Async(environment);
            var settings = CoreWebView2.Settings;
            settings.AreBrowserAcceleratorKeysEnabled = false; // no reload, print or find inside the body
            settings.AreDevToolsEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.AreHostObjectsAllowed = false;

            CoreWebView2.WebMessageReceived += OnMessage;
            CoreWebView2.NewWindowRequested += (_, e) => e.Handled = true;
            // The editor page is the only page this control ever shows.
            CoreWebView2.NavigationStarting += (_, e) => { if (loaded) e.Cancel = true; };

            var navigated = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Completed(object? s, CoreWebView2NavigationCompletedEventArgs e) => navigated.TrySetResult(e.IsSuccess);
            CoreWebView2.NavigationCompleted += Completed;
            CoreWebView2.NavigateToString(Page);
            bool ok = await navigated.Task;
            CoreWebView2.NavigationCompleted -= Completed;
            if (!ok) throw new InvalidOperationException("The message editor page didn't load.");
            loaded = true;
            ready.TrySetResult();
        }
        catch (Exception ex)
        {
            ready.TrySetException(ex);
        }
    }

    void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var doc = JsonDocument.Parse(e.WebMessageAsJson);
        var root = doc.RootElement;
        if (root.TryGetProperty("say", out var say)) Announce?.Invoke(say.GetString()!);
        else if (root.TryGetProperty("command", out var command))
        {
            var name = command.GetString()!;
            // Tab and Shift+Tab leave the body for the next or previous field, as in any text box.
            if (name is "next" or "previous") FindForm()?.SelectNextControl(this, name == "next", true, true, true);
            else Command?.Invoke(name);
        }
        else if (root.TryGetProperty("length", out var length)) TextLength = length.GetInt32();
    }

    /// <summary>
    /// Puts the caret in the body. If this control had focus before Edge was ready,
    /// Edge never received it, so it's handed on again.
    /// </summary>
    public void FocusEditor()
    {
        if (Focused) OnGotFocus(EventArgs.Empty);
        else Focus();
        _ = CoreWebView2?.ExecuteScriptAsync("ed.focus()");
    }

    /// <summary>Runs a script in the editor page and returns its result as JSON.</summary>
    public async Task<string> RunScriptAsync(string script)
    {
        await Ready;
        return await CoreWebView2.ExecuteScriptAsync(script);
    }

    /// <summary>The body as email HTML plus a plain-text version for mail apps that don't show HTML.</summary>
    public async Task<(string Html, string Text)> ExportAsync()
    {
        using var doc = JsonDocument.Parse(await RunScriptAsync("exportBody()"));
        var html = doc.RootElement.GetProperty("html").GetString()!;
        var text = doc.RootElement.GetProperty("text").GetString()!;
        return ($"<div dir=\"ltr\">{html}</div>", text);
    }
}
