namespace Paperbunkr.Mobile.Core.Data;

/// <summary>Keys of the <c>Settings</c> table. Values are strings; enums are stored by name.</summary>
public static class SettingKeys
{
    /// <summary>CE's "display keeps its current direction" fallback (was <c>Catalog.LastUsedDirection</c>).</summary>
    public const string LastUsedDirection = "LastUsedDirection";

    /// <summary>"true" once anything has been added; Welcome shows only while this is unset (design §5).</summary>
    public const string HasEverAdded = "Library.HasEverAdded";

    /// <summary>"true" once <c>catalog.json</c> has been imported (written in the import transaction).</summary>
    public const string CatalogV1Imported = "catalog.v1.imported";

    public const string Theme = "Appearance.Theme";
    public const string DefaultDirection = "Reader.DefaultDirection";
    public const string DefaultFit = "Reader.DefaultFit";
    public const string PageTurnAnimation = "Reader.PageTurnAnimation";
    public const string KeepScreenOn = "Reader.KeepScreenOn";
}
