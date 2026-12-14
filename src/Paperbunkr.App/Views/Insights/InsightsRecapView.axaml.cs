using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Views.Insights;

public partial class InsightsRecapView : UserControl
{
    private RecapViewModel? _recap;

    public InsightsRecapView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Rebind();
    }

    private void Rebind()
    {
        if (_recap is not null)
        {
            _recap.PropertyChanged -= OnRecapChanged;
        }

        _recap = (DataContext as InsightsScreenViewModel)?.Recap;
        if (_recap is not null)
        {
            _recap.PropertyChanged += OnRecapChanged;
        }

        RenderPreview();
    }

    private void OnRecapChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RecapViewModel.Tiles))
        {
            RenderPreview();
        }
    }

    private RecapPosterView? BuildPoster() =>
        _recap?.Snapshot is { } snapshot && _recap.Tiles.Count > 0
            ? new RecapPosterView { DataContext = RecapPosterDisplayModel.From(snapshot.Year, snapshot.IsCurrentYear, _recap.Tiles) }
            : null;

    private void RenderPreview() => PosterPreviewHost.Child = BuildPoster();

    private async void OnExportPosterClick(object? sender, RoutedEventArgs e)
    {
        if (_recap?.Snapshot is not { } snapshot || BuildPoster() is not { } poster)
        {
            return;
        }

        var screen = DataContext as InsightsScreenViewModel;
        string? path = await new FilePickerService().PickSaveFileAsync(
            "Export Year in Review", $"paperbunkr-recap-{snapshot.Year}.png", "png", "PNG Image");
        if (path is null)
        {
            return;
        }

        try
        {
            ControlImageExporter.RenderToPng(PosterExportHost, poster, new Size(1080, 1920), path);
        }
        catch (Exception ex)
        {
            screen?.Activity?.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Error,
                Title = "Couldn't export Year in Review",
                Detail = ex.Message,
                DedupeKey = "recap-export-failed",
            });
        }
    }
}
