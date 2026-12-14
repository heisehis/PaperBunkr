using Avalonia.Controls;

namespace Paperbunkr.App.Scraper;

public partial class ProfileSelectDialogView : UserControl, Paperbunkr.App.Controls.IModalChrome
{
    public string? ModalTitle => "Which profiles should this run use?";

    public string? ModalSubtitle => null;

    public bool ModalShowClose => false;

    public bool ModalBodyScrolls => true;

    public object? TakeModalFooter() => null;

    public ProfileSelectDialogView() => InitializeComponent();
}
