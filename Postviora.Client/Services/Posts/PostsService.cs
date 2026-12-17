using System.Net.Http.Json;
using Postviora.Client.Common.Models;

namespace Postviora.Client.Services.Posts;

public interface IPostsService
{
    Task<ApiResponse<PostResponse>> CreatePostAsync(CreatePostRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<PagedResponse<PostResponse>>> GetAllPostsAsync(GetAllPostsRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<PostResponse>> GetPostByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<List<SocialAccountOptionResponse>>> GetAvailableSocialAccountsAsync(CancellationToken cancellationToken = default);
}

public class PostsService(HttpClient httpClient) : IPostsService
{
    public async Task<ApiResponse<PostResponse>> CreatePostAsync(CreatePostRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.PostAsJsonAsync("api/posts", request, cancellationToken);
            var body = await res.Content.ReadFromJsonAsync<ApiResponse<PostResponse>>(cancellationToken);
            return body ?? new ApiResponse<PostResponse> { Success = res.IsSuccessStatusCode, Message = res.ReasonPhrase ?? "Failed to create post." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<PostResponse> { Success = false, Message = $"Error creating post: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<PagedResponse<PostResponse>>> GetAllPostsAsync(GetAllPostsRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var queryParams = new List<string>
            {
                $"page={request.Page}",
                $"pageSize={request.PageSize}",
                $"sortBy={Uri.EscapeDataString(request.SortBy ?? "date_desc")}"
            };

            if (!string.IsNullOrWhiteSpace(request.Status))
            {
                queryParams.Add($"status={Uri.EscapeDataString(request.Status.Trim())}");
            }

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                queryParams.Add($"search={Uri.EscapeDataString(request.Search.Trim())}");
            }

            var url = $"api/posts?{string.Join("&", queryParams)}";
            var res = await httpClient.GetFromJsonAsync<ApiResponse<PagedResponse<PostResponse>>>(url, cancellationToken);
            return res ?? new ApiResponse<PagedResponse<PostResponse>> { Success = false, Message = "Failed to load posts." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<PagedResponse<PostResponse>> { Success = false, Message = $"Error loading posts: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<PostResponse>> GetPostByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.GetFromJsonAsync<ApiResponse<PostResponse>>($"api/posts/{id}", cancellationToken);
            return res ?? new ApiResponse<PostResponse> { Success = false, Message = "Failed to load post details." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<PostResponse> { Success = false, Message = $"Error loading post details: {ex.Message}" };
        }
    }

    public async Task<ApiResponse<List<SocialAccountOptionResponse>>> GetAvailableSocialAccountsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var res = await httpClient.GetFromJsonAsync<ApiResponse<List<SocialAccountOptionResponse>>>("api/posts/accounts", cancellationToken);
            return res ?? new ApiResponse<List<SocialAccountOptionResponse>> { Success = false, Message = "Failed to load social accounts." };
        }
        catch (Exception ex)
        {
            return new ApiResponse<List<SocialAccountOptionResponse>> { Success = false, Message = $"Error loading social accounts: {ex.Message}" };
        }
    }
}
