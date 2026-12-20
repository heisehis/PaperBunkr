using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Layout;
using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class OverlayShellTests
{
    private sealed class RelayCommand : ICommand
    {
        private readonly Action _execute;
        public int ExecuteCount { get; private set; }
        public RelayCommand(Action execute) => _execute = execute;
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) { ExecuteCount++; _execute(); }
    }

    [Fact]
    public void ScrimClick_WithAllowDismiss_InvokesCloseCommand()
    {
        var invoked = false;
        var command = new RelayCommand(() => invoked = true);
        var shell = new OverlayShell { CloseCommand = command, AllowDismiss = true };

        shell.RequestCloseFromScrim();

        Assert.True(invoked);
        Assert.Equal(1, command.ExecuteCount);
    }

    [Fact]
    public void ScrimClick_WithAllowDismissFalse_DoesNotInvokeCloseCommand()
    {
        var command = new RelayCommand(() => { });
        var shell = new OverlayShell { CloseCommand = command, AllowDismiss = false };

        shell.RequestCloseFromScrim();

        Assert.Equal(0, command.ExecuteCount);
    }

    [Fact]
    public void ScrimClick_NeverFlipsIsOpenDirectly_OnlyInvokesTheCommand()
    {
        var command = new RelayCommand(() => { });
        var shell = new OverlayShell { CloseCommand = command, AllowDismiss = true, IsOpen = true };

        shell.RequestCloseFromScrim();

        Assert.True(shell.IsOpen);
        Assert.Equal(1, command.ExecuteCount);
    }

    [Fact]
    public void IsOpen_DrivesTheControlsOwnIsVisible()
    {
        var shell = new OverlayShell();

        Assert.False(shell.IsVisible);

        shell.IsOpen = true;
        Assert.True(shell.IsVisible);

        shell.IsOpen = false;
        Assert.False(shell.IsVisible);
    }

    [Fact]
    public void NoCloseCommand_ScrimClick_DoesNotThrow()
    {
        var shell = new OverlayShell { AllowDismiss = true };

        var exception = Record.Exception(shell.RequestCloseFromScrim);

        Assert.Null(exception);
    }

    [Fact]
    public void ContentAlignment_DefaultsToCenterCenter_ButIsSettable()
    {
        var shell = new OverlayShell();
        Assert.Equal(HorizontalAlignment.Center, shell.ContentHorizontalAlignment);
        Assert.Equal(VerticalAlignment.Center, shell.ContentVerticalAlignment);

        shell.ContentVerticalAlignment = VerticalAlignment.Stretch;
        Assert.Equal(VerticalAlignment.Stretch, shell.ContentVerticalAlignment);
    }

    [Fact]
    public void ShouldCloseFromScrimClick_true_only_when_the_click_originated_on_the_scrim_itself()
    {
        var scrim = new Border();
        var cardContent = new Border();

        Assert.True(OverlayShell.ShouldCloseFromScrimClick(scrim, scrim));
        Assert.False(OverlayShell.ShouldCloseFromScrimClick(cardContent, scrim));
    }

    [Fact]
    public void ShouldCloseFromScrimClick_false_when_the_scrim_reference_is_not_yet_set()
    {
        Assert.False(OverlayShell.ShouldCloseFromScrimClick(null, null));
    }

    [Fact]
    public void ShowCloseButton_DefaultsToTrue_ButIsSettable()
    {
        var shell = new OverlayShell();
        Assert.True(shell.ShowCloseButton);

        shell.ShowCloseButton = false;
        Assert.False(shell.ShowCloseButton);
    }
}
