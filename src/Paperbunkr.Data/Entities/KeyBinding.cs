namespace Paperbunkr.Data.Entities;

public class KeyBinding
{
    public int Id { get; set; }

    public string CommandId { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;
}
