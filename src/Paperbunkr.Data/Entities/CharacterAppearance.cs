namespace Paperbunkr.Data.Entities;

public class CharacterAppearance
{
    public int Id { get; set; }

    public int CharacterId { get; set; }

    public Character? Character { get; set; }

    public int IssueId { get; set; }

    public Issue? Issue { get; set; }
}
