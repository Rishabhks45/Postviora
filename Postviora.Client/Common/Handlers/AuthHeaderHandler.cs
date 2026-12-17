using System.Net;
using System.Net.Http.Headers;
using Postviora.Client.Common.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace Postviora.Client.Common.Handlers;

public class AuthHeaderHandler(
    ILocalStorageService localStorage,
    NavigationManager navigationManager,
    AuthenticationStateProvider authenticationStateProvider) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var requestPath = request.RequestUri?.AbsolutePath ?? string.Empty;
        var isAuthEndpoint = requestPath.Contains("api/auth/login", StringComparison.OrdinalIgnoreCase) ||
                             requestPath.Contains("api/auth/refresh", StringComparison.OrdinalIgnoreCase);

        if (!isAuthEndpoint)
        {
            try
            {
                var token = await localStorage.GetItemAsync(CustomAuthenticationStateProvider.AuthTokenKey);
                if (!string.IsNullOrWhiteSpace(token))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                }
            }
            catch
            {
                // Storage access during pre-rendering or boot
            }
        }

        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized && !isAuthEndpoint)
        {
            if (authenticationStateProvider is CustomAuthenticationStateProvider customProvider)
            {
                await customProvider.MarkUserAsLoggedOutAsync();
            }

            var currentUri = navigationManager.Uri;
            if (!currentUri.Contains("/login", StringComparison.OrdinalIgnoreCase))
            {
                navigationManager.NavigateTo("/login?expired=true");
            }
        }

        return response;
    }
}
