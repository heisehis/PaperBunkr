namespace Paperbunkr.Data.Entities;

public class Character : IHasEntityProfile
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public EntityImageSource ImageSource { get; set; }

    public DateTime? ImageCheckedAt { get; set; }

    public string? CustomImagePath { get; set; }

    public string? Description { get; set; }

    public string? Aliases { get; set; }

    public List<CharacterAppearance> Appearances { get; set; } = new();
}
