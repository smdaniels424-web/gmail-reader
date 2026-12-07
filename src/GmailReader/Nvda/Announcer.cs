using System.Runtime.InteropServices;
using System.Windows.Forms.Automation;

namespace GmailReader.Nvda;

/// <summary>
/// Sends short status messages ("Archived", "Sent") to the screen reader.
/// Uses NVDA's controller client DLL when it sits next to the exe (speech and braille),
/// otherwise falls back to a standard UI Automation notification.
/// </summary>
public static class Announcer
{
    const string Dll = "nvdaControllerClient.dll";
    static bool controllerUnavailable;

    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int nvdaController_testIfRunning();
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int nvdaController_speakText(string text);
    [DllImport(Dll, CharSet = CharSet.Unicode)] static extern int nvdaController_brailleMessage(string text);

    public static void Say(Control source, string text)
    {
        if (!controllerUnavailable)
        {
            try
            {
                if (nvdaController_testIfRunning() == 0)
                {
                    nvdaController_speakText(text);
                    nvdaController_brailleMessage(text);
                    return;
                }
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            {
                controllerUnavailable = true;
            }
        }
        source.AccessibilityObject.RaiseAutomationNotification(
            AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text);
    }
}
