namespace Paperbunkr.App.Models;

public sealed record NavigationEntry(string ScreenKey, NavigationEntryKind Kind, int EntityId, string Label, int? SecondaryEntityId = null);
