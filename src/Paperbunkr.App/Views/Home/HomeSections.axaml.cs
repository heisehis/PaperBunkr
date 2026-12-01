using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace Paperbunkr.App.Views.Home;

public partial class HomeSections : UserControl
{
    public HomeSections()
    {
        InitializeComponent();
        SectionsHost.ItemTemplate = new HomeSectionTemplateSelector(Lookup);
    }

    internal IDataTemplate? Lookup(string resourceKey) => this.TryFindResource(resourceKey, out var value) ? value as IDataTemplate : null;
}
