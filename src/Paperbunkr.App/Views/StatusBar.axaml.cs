using Avalonia.Controls;
using Avalonia.Threading;

namespace Paperbunkr.App.Views;

public partial class StatusBar : UserControl
{
    public StatusBar()
    {
        InitializeComponent();

        var peekCard = this.FindControl<Border>("PeekCard");
        if (peekCard is not null)
        {
            peekCard.AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => peekCard.Classes.Add("open"));
            peekCard.DetachedFromVisualTree += (_, _) => peekCard.Classes.Remove("open");
        }
    }
}
