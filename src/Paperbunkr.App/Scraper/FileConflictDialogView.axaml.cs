using Avalonia.Controls;

namespace Paperbunkr.App.Scraper;

public partial class FileConflictDialogView : UserControl, Paperbunkr.App.Controls.IModalChrome
{
    public string? ModalTitle => "A file already exists at the destination";

    public string? ModalSubtitle => null;

    public bool ModalShowClose => false;

    public bool ModalBodyScrolls => true;

    public object? TakeModalFooter() => null;

    public FileConflictDialogView() => InitializeComponent();
}
