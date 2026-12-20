using Avalonia.Controls;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class QuickReaderWindow : Window
{
    private readonly IInputService _input;
    private readonly InputHost _inputHost;
    private readonly AppGamepadHost _gamepadHost;
    private readonly System.IDisposable _globalInput;
    private bool _closingAfterShutdown;
    private bool _handingOver;

    public QuickReaderWindow() : this(InputServiceLocator.Current)
    {
    }

    public QuickReaderWindow(IInputService input)
    {
        InitializeComponent();
        _input = input;
        _inputHost = InputHost.Attach(this, input);
        _globalInput = input.Register(InputScope.Global, OnGlobalInputAction);
        _gamepadHost = new AppGamepadHost(this, input, new XInputSource());
    }

    public bool IsClosingDown => _closingAfterShutdown;

    public void CloseForHandOver()
    {
        _handingOver = true;
        Close();
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!_handingOver && DataContext is QuickReaderViewModel { IsUpgrading: true })
        {
            e.Cancel = true;
            return;
        }

        if (_handingOver || _closingAfterShutdown || DataContext is not QuickReaderViewModel viewModel)
        {
            return;
        }

        e.Cancel = true;
        _closingAfterShutdown = true;
        Hide();
        try
        {
            await viewModel.ShutdownAsync();
        }
        catch (System.Exception ex)
        {
            Paperbunkr.App.Services.DiagnosticsService.LogMilestone($"Quick reader shutdown failed: {ex.GetType().Name} {ex.Message}");
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(Close);
    }

    protected override void OnClosed(System.EventArgs e)
    {
        _globalInput.Dispose();
        _gamepadHost.Dispose();
        _inputHost.Dispose();
        base.OnClosed(e);
    }

    private void OnGlobalInputAction(InputActionEventArgs e)
    {
        if (DataContext is not QuickReaderViewModel viewModel)
        {
            return;
        }

        switch (e.Action.Id)
        {
            case InputActionIds.CloseCurrentView:
                if (!viewModel.Reader.TryCloseOverlay())
                {
                    if (viewModel.Reader.IsFullscreen)
                    {
                        viewModel.Reader.ToggleFullscreenCommand.Execute(null);
                    }
                    else
                    {
                        Close();
                    }
                }

                e.Handled = true;
                break;
            case InputActionIds.NavigateBack:
                Close();
                e.Handled = true;
                break;
        }
    }
}
