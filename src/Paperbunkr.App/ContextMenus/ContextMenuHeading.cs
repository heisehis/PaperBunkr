using Avalonia.Media;

namespace Paperbunkr.App.ContextMenus;

public sealed record ContextMenuHeading(IImage? Image, string Title, string Subtitle);

public interface IContextMenuHeadingProvider
{
    ContextMenuHeading? BuildContextMenuHeading(object? target);
}
