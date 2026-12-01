namespace Paperbunkr.Data.Entities;

public interface IHasEntityProfile
{
    int Id { get; }

    string Name { get; }

    string? ImageUrl { get; set; }

    EntityImageSource ImageSource { get; set; }

    DateTime? ImageCheckedAt { get; set; }

    string? CustomImagePath { get; set; }

    string? Description { get; set; }

    string? Aliases { get; set; }
}
