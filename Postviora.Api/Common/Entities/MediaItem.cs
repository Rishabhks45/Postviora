namespace Postviora.Api.Common.Entities;

public class MediaItem : BaseEntity
{
    public string Filename { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string MimeType { get; set; } = string.Empty;
    public string? Dimensions { get; set; }
    public string? ContentHash { get; set; }
    public bool IsReadable { get; set; } = true;
    public DateTimeOffset DiscoveredAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastScannedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<PostMedia> PostMedia { get; set; } = new();
}
