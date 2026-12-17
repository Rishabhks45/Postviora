using System.Net.Http.Json;
using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.MediaLibrary;

public interface IMediaLibraryService
{
    Task<ApiResponse<PagedResponse<MediaItemResponse>>> GetAllMediaItemsAsync(GetAllMediaItemsRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<MediaItemResponse>> GetMediaItemByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<ScanFolderResponse>> ScanFolderAsync(ScanFolderRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<MediaLibraryStatsResponse>> GetMediaStatsAsync(CancellationToken cancellationToken = default);
    string GetPreviewUrl(Guid id);
}

public class MediaLibraryService(HttpClient httpClient) : IMediaLibraryService
{
    public async Task<ApiResponse<PagedResponse<MediaItemResponse>>> GetAllMediaItemsAsync(GetAllMediaItemsRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var queryParams = new List<string>
            {
                $"page={request.Page}",
                $"pageSize={request.PageSize}",
                $"sortBy={Uri.EscapeDataString(request.SortBy ?? "date_desc")}"
            };

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                queryParams.Add($"search={Uri.EscapeDataString(request.Search.Trim())}");
            }

            if (!string.IsNullOrWhiteSpace(request.MediaType))
            {
                queryParams.Add($"mediaType={Uri.EscapeDataString(request.MediaType.Trim())}");
            }

            var url = $"api/media?{string.Join("&", queryParams)}";
            var res = await httpClient.GetFromJsonAsync<ApiResponse<PagedResponse<MediaItemResponse>>>(url, cancellationToken);
            return res ?? new ApiResponse<PagedResponse<MediaItemResponse>> { Success = false, Message = "Failed to load media items." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<PagedResponse<MediaItemResponse>> { Success = false, Message = $"Error loading media: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<MediaItemResponse>> GetMediaItemByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.GetFromJsonAsync<ApiResponse<MediaItemResponse>>($"api/media/{id}", cancellationToken);
            return res ?? new ApiResponse<MediaItemResponse> { Success = false, Message = "Failed to load media item." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<MediaItemResponse> { Success = false, Message = $"Error loading media details: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<ScanFolderResponse>> ScanFolderAsync(ScanFolderRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/media/scan", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<ScanFolderResponse>>(cancellationToken);
            return body ?? new ApiResponse<ScanFolderResponse>
            {
                Success = res.IsSuccessStatusCode,
                Message = res.ReasonPhrase ?? "Failed to scan folder."
            };
        }
        catch (Exception ex)
        {
            return new ApiResponse<ScanFolderResponse> { Success = false, Message = $"Error scanning folder: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<MediaLibraryStatsResponse>> GetMediaStatsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.GetFromJsonAsync<ApiResponse<MediaLibraryStatsResponse>>("api/media/stats", cancellationToken);
            return res ?? new ApiResponse<MediaLibraryStatsResponse> { Success = false, Message = "Failed to load media library statistics." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<MediaLibraryStatsResponse> { Success = false, Message = $"Error loading statistics: {ex.Message}" };
        }
    }

    public string GetPreviewUrl(Guid id)
    {
        var baseAddress = httpClient.BaseAddress?.ToString().TrimEnd('/') ?? string.Empty;
        return $"{baseAddress}/api/media/{id}/preview";
    }
}
