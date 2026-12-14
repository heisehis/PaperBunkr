using System;
using System.Diagnostics;
using System.Security;
using System.Text;

namespace Paperbunkr.App.Services;

public static class TrayToastService
{
    private const string AppUserModelId = "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\WindowsPowerShell\\v1.0\\powershell.exe";

    public static string BuildScript(string title, string body)
    {
        string xml = $"<toast><visual><binding template=\"ToastGeneric\"><text>{SecurityElement.Escape(Trim(title, 80))}</text><text>{SecurityElement.Escape(Trim(body, 200))}</text></binding></visual></toast>";
        string literal = xml.Replace("'", "''");
        return "[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null;" +
               "[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime] | Out-Null;" +
               "$doc = New-Object Windows.Data.Xml.Dom.XmlDocument;" +
               $"$doc.LoadXml('{literal}');" +
               $"[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('{AppUserModelId}').Show([Windows.UI.Notifications.ToastNotification]::new($doc))";
    }

    public static string Encode(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    public static void Show(string title, string body)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var info = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {Encode(BuildScript(title, body))}")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            };
            Process.Start(info);
        }
        catch
        {
        }
    }

    private static string Trim(string text, int max) => text.Length <= max ? text : text[..max];
}
