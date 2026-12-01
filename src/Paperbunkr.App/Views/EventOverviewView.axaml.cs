using System;
using Avalonia.Controls;
using Avalonia.Threading;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class EventOverviewView : UserControl
{
    private EventPageViewModel? _page;

    public EventOverviewView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_page is not null)
            {
                _page.ScrollToPanelRequested -= OnScrollToPanel;
            }

            _page = DataContext as EventPageViewModel;
            if (_page is not null)
            {
                _page.ScrollToPanelRequested += OnScrollToPanel;
            }
        };
    }

    private void OnScrollToPanel(string panel)
    {
        Control target = string.Equals(panel, "related", StringComparison.Ordinal) ? RelatedPanel : IssuesPanel;
        Dispatcher.UIThread.Post(() => target.BringIntoView(), DispatcherPriority.Background);
    }
}
