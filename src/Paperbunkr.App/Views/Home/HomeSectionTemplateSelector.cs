using System;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Paperbunkr.App.ViewModels.Home;

namespace Paperbunkr.App.Views.Home;

public sealed class HomeSectionTemplateSelector : IDataTemplate
{
    private readonly Func<string, IDataTemplate?> _lookup;

    public HomeSectionTemplateSelector(Func<string, IDataTemplate?> lookup) => _lookup = lookup;

    public static string ResourceKeyFor(string sectionKey) => $"HomeSection.{sectionKey}";

    public bool Match(object? data) => data is HomeSectionViewModel;

    public Control? Build(object? param)
        => param is HomeSectionViewModel section && _lookup(ResourceKeyFor(section.Key)) is { } template
            ? template.Build(section)
            : new TextBlock { Text = (param as HomeSectionViewModel)?.Title };
}
