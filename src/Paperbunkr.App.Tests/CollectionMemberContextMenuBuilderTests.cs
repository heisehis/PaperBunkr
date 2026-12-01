using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Collections;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class CollectionMemberContextMenuBuilderTests
{
    private static CollectionMemberRowViewModel MakeRow(int? collectionItemId = 1) =>
        new(new CollectionMember(collectionItemId, 0, CollectionMemberKind.Series, 5, "A Series", null, null, null),
            onRemove: _ => { });

    [Fact]
    public void Build_RemovableRow_ReturnsRemoveEntry()
    {
        var row = MakeRow();
        var builder = new CollectionMemberContextMenuBuilder();

        var entries = builder.Build(row);

        var entry = Assert.Single(entries!);
        Assert.Equal("Remove from Collection", entry.Header);
        Assert.Same(row.RemoveCommand, entry.Command);
        Assert.True(entry.IsEnabled);
    }

    [Fact]
    public void Build_RuleMatchedRow_RemoveCommandCanExecuteIsFalse()
    {
        var row = MakeRow(collectionItemId: null);
        var builder = new CollectionMemberContextMenuBuilder();

        var entries = builder.Build(row);

        Assert.NotNull(entries);
        Assert.False(row.RemoveCommand.CanExecute(null));
    }

    [Fact]
    public void Build_UnrecognizedTarget_ReturnsNull()
    {
        var builder = new CollectionMemberContextMenuBuilder();

        Assert.Null(builder.Build(new object()));
        Assert.Null(builder.Build(null));
    }
}
