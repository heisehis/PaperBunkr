using System.IO.Compression;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Xunit;

namespace Paperbunkr.Data.Tests;

public class PaperbunkrSidecarRestoreTests
{
    private static Issue Source()
    {
        var issue = new Issue { Rating = 4.5f, IsFinalIssue = true, StoryArcNumber = "2", BookCondition = "Fine", BookPrice = 3.99f, BookOwner = "Me" };
        issue.Tags.Add(new IssueTag { Field = IssueTagField.Tags, Value = "Time Travel", Category = "Theme", Weight = IssueTagWeight.Core });
        issue.Tags.Add(new IssueTag { Field = IssueTagField.Genre, Value = "Superhero", Category = "Genre" });
        return issue;
    }

    [Fact]
    public void ApplyTo_RestoresDetails_AndTagCategoryAndWeight()
    {
        var target = new Issue();
        target.MergeFrom(IssueTagField.Tags, new[] { "time travel" });

        PaperbunkrSidecar.FromIssue(Source()).ApplyTo(target);

        Assert.Equal(4.5f, target.Rating);
        Assert.True(target.IsFinalIssue);
        Assert.Equal("2", target.StoryArcNumber);
        Assert.Equal("Fine", target.BookCondition);
        Assert.Equal(3.99f, target.BookPrice);
        Assert.Equal("Me", target.BookOwner);
        var tag = Assert.Single(target.Tags, t => t.Field == IssueTagField.Tags);
        Assert.Equal(("Theme", IssueTagWeight.Core), (tag.Category, tag.Weight));
        Assert.Equal("Superhero", Assert.Single(target.Tags, t => t.Field == IssueTagField.Genre).Value);
    }

    [Fact]
    public void ApplyTo_OnlyIfBlank_KeepsWhatTheLibraryAlreadyHas()
    {
        var target = new Issue { Rating = 1f };
        target.Tags.Add(new IssueTag { Field = IssueTagField.Tags, Value = "Time Travel", Category = "Mine", Weight = IssueTagWeight.Incidental });
        target.Tags.Add(new IssueTag { Field = IssueTagField.Genre, Value = "Horror", Category = "Genre" });

        PaperbunkrSidecar.FromIssue(Source()).ApplyTo(target, onlyIfBlank: true);

        Assert.Equal(1f, target.Rating);
        Assert.Equal("Fine", target.BookCondition);
        var tag = Assert.Single(target.Tags, t => t.Field == IssueTagField.Tags);
        Assert.Equal(("Mine", IssueTagWeight.Incidental), (tag.Category, tag.Weight));
        Assert.Equal("Horror", Assert.Single(target.Tags, t => t.Field == IssueTagField.Genre).Value);
    }

    [Fact]
    public void Reader_ReadsFromACbz_AndIgnoresABrokenOrMissingOne()
    {
        string root = Directory.CreateTempSubdirectory("pbsidecar").FullName;
        try
        {
            string cbz = Path.Combine(root, "a.cbz");
            using (var zip = ZipFile.Open(cbz, ZipArchiveMode.Create))
            {
                using var stream = zip.CreateEntry("paperbunkr.json").Open();
                stream.Write(PaperbunkrSidecar.FromIssue(Source()).ToJsonBytes());
            }

            string broken = Path.Combine(root, "b.cbz");
            File.WriteAllText(broken, "not a zip");

            Assert.Equal(4.5f, EmbeddedSidecarReader.TryRead(cbz)!.Rating);
            Assert.Null(EmbeddedSidecarReader.TryRead(broken));
            Assert.Null(EmbeddedSidecarReader.TryRead(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
