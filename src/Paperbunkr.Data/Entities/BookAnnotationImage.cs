namespace Paperbunkr.Data.Entities;

public class BookAnnotationImage
{
    public int Id { get; set; }

    public int BookId { get; set; }

    public Book? Book { get; set; }

    public int PageIndex { get; set; }

    public double RectX { get; set; }

    public double RectY { get; set; }

    public double RectWidth { get; set; }

    public double RectHeight { get; set; }

    public string ImagePath { get; set; } = string.Empty;

    public string? Note { get; set; }

    public DateTime CreatedTime { get; set; }
}
