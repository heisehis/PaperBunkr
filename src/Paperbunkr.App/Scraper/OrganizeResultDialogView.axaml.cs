using Avalonia.Controls;

namespace Paperbunkr.App.Scraper;

public partial class OrganizeResultDialogView : UserControl, Paperbunkr.App.Controls.IModalChrome
{
    public string? ModalTitle => (DataContext as OrganizeResultDialogViewModel)?.Headline;

    public string? ModalSubtitle => null;

    public bool ModalShowClose => false;

    public bool ModalBodyScrolls => true;

    public object? TakeModalFooter() => null;

    public OrganizeResultDialogView() => InitializeComponent();
}
