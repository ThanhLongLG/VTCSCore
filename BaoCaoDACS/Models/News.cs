namespace BaoCaoDACS.Models;

public class News
{
    public int NewsId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Summary { get; set; }

    public string Content { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public DateTime PublishedAt { get; set; } = DateTime.Now;

    public DateTime? ExpiresAt { get; set; }

    public bool IsPublished { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime? UpdatedAt { get; set; }
}
