using System;
using System.Threading.Tasks;
using Paperbunkr.App.Services;

namespace Paperbunkr.App.ViewModels;

public sealed class ContinuityScreenNavigation
{
    public Action<Paperbunkr.Data.Entities.ComicMetadataEntityKind, int, int?> OpenEntity { get; init; } = (_, _, _) => { };

    public Action<Paperbunkr.Data.Entities.ComicMetadataEntityKind, int> OpenMapFeaturing { get; init; } = (_, _) => { };
    public Action<string>? ShowInLibrary { get; init; }
    public Action<int> GoToSeriesDetail { get; init; } = _ => { };

    public Action<int> GoToReader { get; init; } = _ => { };

    public Action<int, int> GoToReaderInEvent { get; init; } = (_, _) => { };

    public Action<int> GoToReadingList { get; init; } = _ => { };

    public Action<string, string> Notify { get; init; } = (_, _) => { };

    public IActivityService Activity { get; init; } = new ActivityService();

    public Action<int> OpenEvent { get; init; } = _ => { };
    public Action<int, bool> OpenEventSmartFill { get; init; } = (_, _) => { };

    public Action<int> OpenEventMap { get; init; } = _ => { };

    public Action<int> OpenContinuity { get; init; } = _ => { };

    public Action<int?> OpenSuggestions { get; init; } = _ => { };

    public Action<int> DeleteEvent { get; init; } = _ => { };

    public Action<int> DeleteContinuity { get; init; } = _ => { };

    public Action SidebarChanged { get; init; } = () => { };

    public Action TogglePin { get; init; } = () => { };

    public Action RemoveCurrent { get; init; } = () => { };

    public Func<Func<object?>, Task<object?>> Runner { get; init; } = work => Task.Run(work);

    public Func<Paperbunkr.Data.Gcd.GcdDataStore?> OpenGcd { get; init; } = () => Paperbunkr.Data.Gcd.GcdDataStore.TryOpen();
}
