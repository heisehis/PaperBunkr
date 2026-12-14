using Avalonia.Controls;

namespace Paperbunkr.App.Scraper;

public partial class OrganizePreviewDialogView : UserControl, Paperbunkr.App.Controls.IModalChrome
{
    public string? ModalTitle => (DataContext as OrganizePreviewDialogViewModel)?.Title;

    public string? ModalSubtitle => (DataContext as OrganizePreviewDialogViewModel)?.Subtitle;

    public bool ModalShowClose => false;

    public bool ModalBodyScrolls => true;

    public object? TakeModalFooter() => null;

    public OrganizePreviewDialogView() => InitializeComponent();
}
