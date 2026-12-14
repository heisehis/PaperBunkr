using System;
using System.Collections.Generic;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Controls;
using Paperbunkr.App.Services.Input;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views;

public partial class DetailHeaderBar : UserControl
{
    public static readonly StyledProperty<ICommand?> BackCommandProperty =
        AvaloniaProperty.Register<DetailHeaderBar, ICommand?>(nameof(BackCommand));

    public static readonly StyledProperty<object?> ViewContentProperty =
        AvaloniaProperty.Register<DetailHeaderBar, object?>(nameof(ViewContent));

    private const double CommandBoxWideMinWidth = 760;

    public DetailHeaderBar()
    {
        InitializeComponent();
        BackButton.Click += (_, _) =>
        {
            if (BackCommand is { } back && back.CanExecute(null))
            {
                ScreenInput.Deferred(() => back.Execute(null));
            }
        };
        CommandButton.Click += (_, _) => Main?.OpenQuickOpenCommand.Execute(null);
        MoreButton.Click += (_, _) =>
        {
            if (MoreEntries?.Invoke() is { Count: > 0 } entries)
            {
                ContextMenuHost.ShowMenu(MoreButton, entries);
            }
        };
        SizeChanged += (_, e) => CommandButton.Width = e.NewSize.Width >= CommandBoxWideMinWidth ? 220 : double.NaN;
        AttachedToVisualTree += (_, _) => Crumbs.DataContext = Main;
    }

    public Func<IReadOnlyList<ContextMenuEntry>?>? MoreEntries { get; set; }

    public ICommand? BackCommand
    {
        get => GetValue(BackCommandProperty);
        set => SetValue(BackCommandProperty, value);
    }

    public object? ViewContent
    {
        get => GetValue(ViewContentProperty);
        set => SetValue(ViewContentProperty, value);
    }

    private MainViewModel? Main => TopLevel.GetTopLevel(this)?.DataContext as MainViewModel;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ViewContentProperty && ViewMenuHost is not null)
        {
            ViewMenuHost.Content = change.NewValue;
        }
    }
}
