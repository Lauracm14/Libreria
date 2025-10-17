namespace DigitalLibrary.Domain.Entities;

public class Book
{    
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = default!;
    public string Author { get; set; } = default!;
    public int Year { get; set; }
    public string? CoverImageUrl { get; set; }
}
