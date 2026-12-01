namespace Paperbunkr.App.Scraper;

public static class ScheduledCoordinators
{
    public static ScrapeCoordinator? Scraper { get; set; }

    public static OrganizeCoordinator? Organizer { get; set; }
}
