namespace DigitalLibrary.Domain.Entities;

public class UserBook
{public string UserId { get; set; } = default!;
    public Guid BookId { get; set; }

    public int? Rating { get; set; } // 1-5
    public string? Review { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

