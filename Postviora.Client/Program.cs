using FluentValidation;
using Postviora.Client;
using Postviora.Client.Common.Auth;
using Postviora.Client.Common.Handlers;
using Postviora.Client.Common.Services;
using Postviora.Client.Services.Auth;
using Postviora.Client.Services.MediaLibrary;
using Postviora.Client.Services.Posts;
using Postviora.Client.Services.Settings;
using Postviora.Client.Services.Scheduler;
using Postviora.Client.Services.SocialAccounts;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// 1. API Base URL (Default to Postviora.Api port 5094)
var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5094";

// 2. Core Authentication & Authorization
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<ILocalStorageService, LocalStorageService>();
builder.Services.AddScoped<CustomAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<CustomAuthenticationStateProvider>());

// 3. HTTP Client with Delegating Handler
builder.Services.AddTransient<AuthHeaderHandler>();
builder.Services.AddScoped(sp =>
{
    var localStorage = sp.GetRequiredService<ILocalStorageService>();
    var navManager = sp.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
    var authStateProvider = sp.GetRequiredService<AuthenticationStateProvider>();
    var handler = new AuthHeaderHandler(localStorage, navManager, authStateProvider)
    {
        InnerHandler = new HttpClientHandler()
    };
    return new HttpClient(handler) { BaseAddress = new Uri(apiBaseUrl) };
});

// 4. MudBlazor Services
builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
    config.SnackbarConfiguration.PreventDuplicates = false;
    config.SnackbarConfiguration.NewestOnTop = true;
    config.SnackbarConfiguration.ShowCloseIcon = true;
    config.SnackbarConfiguration.VisibleStateDuration = 3000;
    config.PopoverOptions.ThrowOnDuplicateProvider = false;
});

// 5. Domain Services & State
builder.Services.AddScoped<CurrentSessionState>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISettingsService, SettingsService>();
builder.Services.AddScoped<IMediaLibraryService, MediaLibraryService>();
builder.Services.AddScoped<IPostsService, PostsService>();
builder.Services.AddScoped<ISocialAccountsService, SocialAccountsService>();
builder.Services.AddScoped<ISchedulerService, SchedulerService>();

// 6. FluentValidation Scanning
builder.Services.AddValidatorsFromAssemblyContaining<LoginRequest>();

await builder.Build().RunAsync();
