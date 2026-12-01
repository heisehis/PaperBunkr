namespace Paperbunkr.Data.Entities;

public class AcquisitionSettings
{
    public int Id { get; set; } = 1;

    public bool Enabled { get; set; }

    public string ProwlarrUrl { get; set; } = string.Empty;

    public string QBittorrentUrl { get; set; } = string.Empty;

    public string QBittorrentCategory { get; set; } = "paperbunkr-comics";

    public string DestinationFolderPath { get; set; } = string.Empty;

    public int PollIntervalMinutes { get; set; } = 60;

    public DateTime? PullListRefreshedAt { get; set; }

    public int MinSizeMb { get; set; }

    public int MaxSizeMb { get; set; } = 500;

    public string PreferredReleaseGroups { get; set; } = string.Empty;

    public string IgnoredWords { get; set; } = string.Empty;

    public bool PreferCbz { get; set; } = true;

    public bool AutoGrab { get; set; }

    public int AutoGrabMinScore { get; set; } = 20;

    public string RenameTemplate { get; set; } = DefaultRenameTemplate;

    public const string DefaultRenameTemplate = "{<publisher>}/{<series>} ({<volumeyear>})/{<series>} #{<number3>}";

    public const string LegacyDefaultRenameTemplate = "{publisher}/{series} ({volumeyear})/{series} #{number:000}";

    public TemplateGrammar RenameTemplateGrammar { get; set; } = TemplateGrammar.Organizer;

    public string? RenameTemplateOriginal { get; set; }

    public bool RenameTemplateUpgradeFailed { get; set; }

    public bool WriteComicInfo { get; set; } = true;

    public bool MoveOriginalOnImport { get; set; }

    public bool ScrapeOnImport { get; set; } = true;
}

public enum TemplateGrammar
{
    Import = 0,

    Organizer = 1,
}
