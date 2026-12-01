namespace Paperbunkr.App.Models;

public interface ISelectableCard
{
    int Id { get; }
    bool IsSelected { get; set; }
}
