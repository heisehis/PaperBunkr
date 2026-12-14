namespace Paperbunkr.App.Controls;

public interface IModalChrome
{
    string? ModalTitle { get; }

    string? ModalSubtitle { get; }

    bool ModalShowClose { get; }

    bool ModalBodyScrolls { get; }

    object? TakeModalFooter();
}
