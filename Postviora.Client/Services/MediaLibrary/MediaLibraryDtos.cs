using FluentValidation;

namespace Postviora.Client.Services.MediaLibrary;

public sealed class ScanFolderRequest
{
    public string? FolderPath { get; set; }
    public bool Recursive { get; set; } = true;
}

public class ScanFolderRequestValidator : AbstractValidator<ScanFolderRequest>
{
    public ScanFolderRequestValidator()
    {
    }
}

public sealed class GetAllMediaItemsRequest
{
    public string? Search { get; set; }
    public string? MediaType { get; set; } // "image", "video", or null
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 24;
    public string SortBy { get; set; } = "date_desc";
}

public class GetAllMediaItemsRequestValidator : AbstractValidator<GetAllMediaItemsRequest>
{
    public GetAllMediaItemsRequestValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1).WithMessage("Page number must be at least 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100).WithMessage("Page size must be between 1 and 100.");
    }
}

public sealed class MediaItemResponse
{
    public Guid Id { get; init; }
    public string Filename { get; init; } = string.Empty;
    public string FilePath { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public string FileSizeFormatted { get; init; } = string.Empty;
    public string MimeType { get; init; } = string.Empty;
    public string? Dimensions { get; init; }
    public string? ContentHash { get; init; }
    public bool IsReadable { get; init; }
    public DateTimeOffset DiscoveredAt { get; init; }
    public DateTimeOffset LastScannedAt { get; init; }
    public string PreviewUrl { get; init; } = string.Empty;
}

public sealed class ScanFolderResponse
{
    public int DiscoveredCount { get; init; }
    public int NewItemsCount { get; init; }
    public int ExistingItemsCount { get; init; }
    public long ScanDurationMs { get; init; }
    public string ScannedFolderPath { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}

public sealed class MediaLibraryStatsResponse
{
    public int TotalItems { get; init; }
    public int ImagesCount { get; init; }
    public int VideosCount { get; init; }
    public long TotalSizeBytes { get; init; }
    public string TotalSizeFormatted { get; init; } = string.Empty;
    public DateTimeOffset? LastScannedAt { get; init; }
    public string ConfiguredFolderPath { get; init; } = string.Empty;
}
