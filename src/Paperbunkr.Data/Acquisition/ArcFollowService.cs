using Paperbunkr.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.ComicVine;
using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.Data.Acquisition;

public sealed record ArcFollowResult(int ListsChecked, int IssuesAdded, int Requested, int Unresolved, IReadOnlyList<string> Problems);

public static class ArcFollowService
{
    public static async Task<ArcFollowResult> RunAsync(
        PaperbunkrDbContext context, IComicVineClient? comicVine, CancellationToken cancellationToken,
        IReadingListSource? sourceOverride = null, Action<int, int>? progress = null, Func<ComicProvider, IComicVineClient?>? clientFor = null)
    {
        var lists = context.ReadingLists
            .Where(l => l.FollowArc && l.Source != null && l.ArcId != null)
            .OrderBy(l => l.Name)
            .Select(l => new { l.Id, l.Name })
            .ToList();

        int added = 0, requested = 0, unresolved = 0, checkedCount = 0;
        var problems = new List<string>();

        for (int i = 0; i < lists.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Invoke(i, lists.Count);
            var list = lists[i];

            try
            {
                var refresh = await ArcReadingListBuilder.RefreshAsync(context, list.Id, cancellationToken, sourceOverride).ConfigureAwait(false);
                added += refresh.AddedCount;

                if (comicVine is not null || clientFor is not null)
                {
                    var result = await ArcRequestService.RequestMissingAsync(context, list.Id, comicVine, cancellationToken, clientFor).ConfigureAwait(false);
                    requested += result.Requested;
                    unresolved += result.Unresolved.Count;
                }

                context.ReadingLists.Where(l => l.Id == list.Id).ExecuteUpdate(u => u.SetProperty(l => l.LastFollowedAt, DateTime.UtcNow));
                checkedCount++;
            }
            catch (Exception ex) when (ex is ReadingListSourceException or InvalidOperationException)
            {
                problems.Add($"{list.Name}: {ex.Message}");
            }
            catch (ComicVineException ex) when (ex.ApiStatusCode is 100 or 107)
            {
                problems.Add($"{list.Name}: {ex.Message}");
                break;
            }
            catch (ComicVineException ex)
            {
                problems.Add($"{list.Name}: {ex.Message}");
            }
        }

        progress?.Invoke(lists.Count, lists.Count);
        return new ArcFollowResult(checkedCount, added, requested, unresolved, problems);
    }
}
