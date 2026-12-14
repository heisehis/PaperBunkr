using Avalonia.Controls;

namespace Paperbunkr.App.Views;

public partial class ActivityDrawerView : UserControl
{
    public ActivityDrawerView()
    {
        InitializeComponent();
        Classes.CollectionChanged += (_, _) => MirrorRevealClasses();
        MirrorRevealClasses();
    }

    private void MirrorRevealClasses()
    {
        DrawerRoot.Classes.Set("open", Classes.Contains("open"));
        DrawerRoot.Classes.Set("closing", Classes.Contains("closing"));
    }
}
