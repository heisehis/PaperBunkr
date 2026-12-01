using System.Collections.Generic;
using System.ComponentModel;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public interface IDetailHeaderSource : INotifyPropertyChanged
{
    IBrush CoverBrush { get; }

    Bitmap? CoverImage { get; }

    Bitmap? BackdropImage { get; }

    string HeaderTitle { get; }

    string? SecondaryTitle { get; }

    string MetaLine { get; }

    DetailMetaBadgeGroup MetaBadges => new(System.Array.Empty<DetailMetaBadge>());

    bool HasMetaBadges => MetaBadges.TotalCount > 0;

    string? IssueSummaryLine => null;

    string? Synopsis => null;

    string? SharedElementKey => null;

    IReadOnlyList<DetailHeroAction> Actions { get; }

    string? ReadingStatus => null;

    ReadingStatusPickerViewModel? ReadingStatusPicker => null;

    DetailHeroProgress? TrackerProgress { get; }
}
