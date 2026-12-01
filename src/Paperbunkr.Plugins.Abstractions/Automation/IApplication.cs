using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Automation;

public interface IApplication
{
    string ProductVersion { get; }

    void Restart();

    void ScanFolders();

    IEnumerable<Issue> GetLibraryBooks();

    Issue? GetBook(int issueId);

    bool RemoveBook(Issue issue);

    bool SetCustomBookThumbnail(Issue issue, byte[] imageBytes);

    byte[]? GetComicPage(Issue issue, int page);

    byte[]? GetComicThumbnail(Issue issue);

    Task<string?> ReadInternetAsync(string url);

    int AskQuestion(string question, string buttonText, string optionText);

    void ShowComicInfo(IEnumerable<Issue> books);

    int GetOrCreateSeriesId(string seriesName);

    Issue? AddNewBook(int seriesId, bool showDialog);

    byte[]? GetComicPublisherIcon(Issue issue);

    byte[]? GetComicImprintIcon(Issue issue);

    byte[]? GetComicAgeRatingIcon(Issue issue);

    byte[]? GetComicFormatIcon(Issue issue);

    IDictionary<string, string> GetComicFields();
}
