using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Threading;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Services;

public static class DiagnosticsService
{
    private const int MaxCrashLogsRetained = 20;

    private static readonly object WriteLock = new();

    internal static string? LogDirectoryOverride { get; set; }

    internal static int? MaxCrashLogsRetainedOverride { get; set; }

    public static string LogDirectory => LogDirectoryOverride ?? GetDefaultLogDirectory();

    private static string StartupLogPath => Path.Combine(LogDirectory, "startup.log");

    public static void Install()
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
        }
        catch
        {
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var exception = e.ExceptionObject as Exception;
            LogCrash("AppDomain.UnhandledException", exception, e.IsTerminating);
            ShowCrashDialogAndExit("AppDomain.UnhandledException", exception, allowContinue: false);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogCrash("TaskScheduler.UnobservedTaskException", e.Exception, isTerminating: false);
            e.SetObserved();
        };

        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            LogCrash("Dispatcher.UIThread.UnhandledException", e.Exception, isTerminating: true);
            var outcome = ShowCrashDialog("Dispatcher.UIThread.UnhandledException", e.Exception, allowContinue: true);
            if (outcome == CrashOutcome.Continue)
            {
                e.Handled = true;
                return;
            }

            ActOnCrashOutcome(outcome);
        };

        LogMilestone("Diagnostics installed.");
    }

    public static void ReportFatalStartupError(string context, Exception exception)
    {
        LogCrash(context, exception, isTerminating: true);
        ShowCrashDialogAndExit(context, exception, allowContinue: false);
    }

    private static void ShowCrashDialogAndExit(string context, Exception? exception, bool allowContinue)
    {
        var outcome = ShowCrashDialog(context, exception, allowContinue);
        ActOnCrashOutcome(outcome);
        Environment.Exit(1);
    }

    private static void ActOnCrashOutcome(CrashOutcome? outcome)
    {
        if (outcome != CrashOutcome.Restart)
        {
            return;
        }

        try
        {
            string? exePath = Environment.ProcessPath;
            if (exePath is not null)
            {
                SingleInstance.Current?.Dispose();
                Process.Start(exePath);
            }
        }
        catch
        {
        }

        Environment.Exit(0);
    }

    private static CrashOutcome? ShowCrashDialog(string context, Exception? exception, bool allowContinue)
    {
        try
        {
            if (Application.Current is null)
            {
                return null;
            }

            string report = BuildReport(context, exception, isTerminating: allowContinue is false);
            return Dispatcher.UIThread.CheckAccess()
                ? CrashReportWindow.ShowModal(report, allowContinue)
                : Dispatcher.UIThread.Invoke(() => CrashReportWindow.ShowModal(report, allowContinue));
        }
        catch
        {
            return null;
        }
    }

    public static void LogMilestone(string message)
    {
        AppendLine(StartupLogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}");
    }

    public static void LogCrash(string context, Exception? exception, bool isTerminating)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            string fileName = $"crash-{DateTime.Now:yyyyMMdd-HHmmss-fff}.log";
            string path = Path.Combine(LogDirectory, fileName);

            lock (WriteLock)
            {
                File.WriteAllText(path, BuildReport(context, exception, isTerminating));
            }

            LogMilestone($"CRASH [{context}] terminating={isTerminating} -> {fileName}");
            PruneOldCrashLogs();
        }
        catch
        {
        }
    }

    private static string BuildReport(string context, Exception? exception, bool isTerminating)
    {
        var sb = new StringBuilder();
        WriteProgramInfo(sb);
        sb.AppendLine(new string('-', 20));
        sb.AppendLine($"Context      : {context}");
        sb.AppendLine($"Terminating  : {isTerminating}");
        AppendException(sb, exception);
        sb.AppendLine(new string('-', 20));
        sb.AppendLine($"Report generated at: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
        return sb.ToString();
    }

    private static void WriteProgramInfo(StringBuilder sb)
    {
        var entryAssembly = Assembly.GetEntryAssembly();
        sb.AppendLine("Application  : Paperbunkr");
        sb.AppendLine($"Version      : {ReleaseVersion.DisplayStringWithBuild}");
        sb.AppendLine($"Assembly     : {entryAssembly?.GetName().Version}");
        sb.AppendLine($"OS           : {Environment.OSVersion} ({(Environment.Is64BitProcess ? "64" : "32")}-bit)");
        sb.AppendLine($".NET         : {Environment.Version}");
        sb.AppendLine($"Processors   : {Environment.ProcessorCount}");
        sb.AppendLine($"Working set  : {Environment.WorkingSet / 1024 / 1024} MB");

        try
        {
            sb.Append(Performance.PerformanceSnapshot.Capture().Describe());
        }
        catch (Exception)
        {
        }
    }

    private static void AppendException(StringBuilder sb, Exception? exception)
    {
        int depth = 0;
        while (exception is not null)
        {
            sb.AppendLine(new string('-', 20));
            sb.AppendLine(depth == 0 ? exception.GetType().FullName : $"Inner ({depth}): {exception.GetType().FullName}");
            if (exception.TargetSite is not null)
            {
                sb.AppendLine(exception.TargetSite.ToString());
            }

            sb.AppendLine(exception.Message);
            sb.AppendLine(exception.StackTrace);
            exception = exception.InnerException;
            depth++;
        }
    }

    private static void AppendLine(string path, string line)
    {
        try
        {
            lock (WriteLock)
            {
                File.AppendAllText(path, line + Environment.NewLine);
            }
        }
        catch
        {
        }
    }

    private static void PruneOldCrashLogs()
    {
        try
        {
            var stale = new DirectoryInfo(LogDirectory)
                .GetFiles("crash-*.log")
                .OrderByDescending(f => f.CreationTimeUtc)
                .Skip(MaxCrashLogsRetainedOverride ?? MaxCrashLogsRetained);

            foreach (var file in stale)
            {
                file.Delete();
            }
        }
        catch
        {
        }
    }

    private static string GetDefaultLogDirectory()
    {
        return Paperbunkr.Data.AppDataPaths.Combine("logs");
    }
}
