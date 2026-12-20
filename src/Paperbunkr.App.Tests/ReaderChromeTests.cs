using System;
using System.Globalization;
using System.Windows.Input;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Paperbunkr.App.Views;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class ReaderChromeTests
{
    private sealed class StubCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) { }
    }

    private sealed class RelayStubCommand : ICommand
    {
        private readonly Action _execute;
        public RelayStubCommand(Action execute) => _execute = execute;
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute();
    }

    [Fact]
    public void CommandProperties_RoundTrip()
    {
        var command = new StubCommand();
        var chrome = new ReaderChrome
        {
            TocCommand = command,
            SearchCommand = command,
            BookmarksCommand = command,
            HighlightsCommand = command,
            ExportCommand = command,
            CapturesCommand = command,
            CaptureToggleCommand = command,
            FontThemeCommand = command,
            CloseCommand = command,
            PreviousCommand = command,
            NextCommand = command,
        };

        Assert.Same(command, chrome.TocCommand);
        Assert.Same(command, chrome.SearchCommand);
        Assert.Same(command, chrome.BookmarksCommand);
        Assert.Same(command, chrome.HighlightsCommand);
        Assert.Same(command, chrome.ExportCommand);
        Assert.Same(command, chrome.CapturesCommand);
        Assert.Same(command, chrome.CaptureToggleCommand);
        Assert.Same(command, chrome.FontThemeCommand);
        Assert.Same(command, chrome.CloseCommand);
        Assert.Same(command, chrome.PreviousCommand);
        Assert.Same(command, chrome.NextCommand);
    }

    [Fact]
    public void EveryFeatureCommand_IsNullByDefault()
    {
        var chrome = new ReaderChrome();

        Assert.Null(chrome.TocCommand);
        Assert.Null(chrome.SearchCommand);
        Assert.Null(chrome.BookmarksCommand);
        Assert.Null(chrome.HighlightsCommand);
        Assert.Null(chrome.ExportCommand);
        Assert.Null(chrome.CapturesCommand);
        Assert.Null(chrome.CaptureToggleCommand);
        Assert.Null(chrome.FontThemeCommand);
        Assert.Null(chrome.CloseCommand);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsNotNullConverter_MatchesReaderChromeAxamlsOwnUsage(bool bindCommand)
    {
        ICommand? command = bindCommand ? new StubCommand() : null;
        object? result = ObjectConverters.IsNotNull.Convert(command, typeof(bool), null, CultureInfo.InvariantCulture);
        Assert.Equal(bindCommand, result);
    }

    [Fact]
    public void ProgressProperties_RoundTrip()
    {
        var chrome = new ReaderChrome { ProgressFraction = 0.42, ProgressLabel = "Chapter 6 · 42%" };

        Assert.Equal(0.42, chrome.ProgressFraction);
        Assert.Equal("Chapter 6 · 42%", chrome.ProgressLabel);
    }

    [Fact]
    public void OnPreviousButtonClick_RaisesPreviousRequested_EvenWithNoCommandBound()
    {
        var chrome = new ReaderChrome();
        bool fired = false;
        chrome.PreviousRequested += (_, _) => fired = true;

        chrome.OnPreviousButtonClick(null, new RoutedEventArgs());

        Assert.True(fired);
    }

    [Fact]
    public void OnNextButtonClick_RaisesNextRequested_AndExecutesTheBoundCommand()
    {
        var chrome = new ReaderChrome();
        bool eventFired = false;
        bool commandExecuted = false;
        chrome.NextRequested += (_, _) => eventFired = true;
        chrome.NextCommand = new RelayStubCommand(() => commandExecuted = true);

        chrome.OnNextButtonClick(null, new RoutedEventArgs());

        Assert.True(eventFired);
        Assert.True(commandExecuted);
    }

    [Fact]
    public void OnPreviousButtonClick_DoesNotThrow_WhenNoCommandBound()
    {
        var chrome = new ReaderChrome();
        chrome.OnPreviousButtonClick(null, new RoutedEventArgs());
    }
}
