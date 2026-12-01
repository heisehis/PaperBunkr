using System;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.Views;

public partial class CrashReportWindow : Window
{
    private readonly string _report;

    public CrashOutcome Outcome { get; private set; } = CrashOutcome.Exit;

    public CrashReportWindow() : this(string.Empty, allowContinue: false)
    {
    }

    public CrashReportWindow(string report, bool allowContinue)
    {
        InitializeComponent();
        _report = report;
        ReportTextBox.Text = report;
        ContinueButton.IsVisible = allowContinue;
    }

    private async void OnCopyClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var clipboard = Avalonia.Controls.TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(_report);
        }
    }

    private async void OnSaveClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var topLevel = Avalonia.Controls.TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Crash Report",
            SuggestedFileName = $"paperbunkr-crash-{DateTime.Now:yyyyMMdd-HHmmss}.log",
            DefaultExtension = "log",
            FileTypeChoices = new[] { new FilePickerFileType("Log files") { Patterns = new[] { "*.log" } } },
        });

        if (file is not null)
        {
            await using var stream = await file.OpenWriteAsync();
            using var writer = new System.IO.StreamWriter(stream);
            await writer.WriteAsync(_report);
        }
    }

    private void OnRestartClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Outcome = CrashOutcome.Restart;
        Close();
    }

    private void OnExitClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Outcome = CrashOutcome.Exit;
        Close();
    }

    private void OnContinueClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Outcome = CrashOutcome.Continue;
        Close();
    }

    public static CrashOutcome ShowModal(string report, bool allowContinue)
    {
        var window = new CrashReportWindow(report, allowContinue);
        var frame = new DispatcherFrame();
        window.Closed += (_, _) => frame.Continue = false;
        window.Show();
        Dispatcher.UIThread.PushFrame(frame);
        return window.Outcome;
    }
}
