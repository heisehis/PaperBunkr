using Avalonia.Controls;
using Paperbunkr.App.Controls;

namespace Paperbunkr.App.Scraper;

public partial class ScrapeBatchSummaryDialogView : UserControl, IModalChrome
{
    public ScrapeBatchSummaryDialogView() => InitializeComponent();

    public string? ModalTitle => "Scrape complete";

    public string? ModalSubtitle => (DataContext as ScrapeBatchSummaryDialogViewModel)?.Subtitle;

    public bool ModalShowClose => false;

    public bool ModalBodyScrolls => false;

    public object? TakeModalFooter() => ModalChrome.Detach(ModalFooterPanel, DataContext);
}
