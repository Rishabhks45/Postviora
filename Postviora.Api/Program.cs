using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Postviora.Api.Common.DependencyInjection;
using Postviora.Api.Common.Entities;
using Postviora.Api.Common.Filters;
using Postviora.Api.Common.Middleware;
using Postviora.Api.Common.OpenApi;
using Postviora.Api.Common.Security;
using Postviora.Api.Features.Auth;
using Postviora.Api.Features.Scheduler;
using Postviora.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Lowercase URLs
builder.Services.AddRouting(options => options.LowercaseUrls = true);

// 2. CORS Policy for Blazor WASM
builder.Services.AddCors(options =>
{
    options.AddPolicy("BlazorWasmOrigin", policy =>
    {
        var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
                             ?? [
                                 "http://localhost:5035",
                                 "https://localhost:7081",
                                 "http://localhost:5293",
                                 "http://localhost:5000"
                             ];

        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// 3. Controllers & JSON Serialization Configuration
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<FluentValidationActionFilter>();
    })
    .AddJsonOptions(options => ConfigureSerializer(options.JsonSerializerOptions));

builder.Services.AddValidatorsFromAssemblyContaining<LoginRequest>();
builder.Services.ConfigureHttpJsonOptions(options => ConfigureSerializer(options.SerializerOptions));

// 4. Feature Services Auto-Discovery & Core Utilities
builder.Services.AddHttpClient();
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddSingleton<JwtTokenIssuer>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddFeatureServices();
builder.Services.AddHostedService<SchedulerBackgroundWorker>();

// 5. PostgreSQL Database Context
var connectionString = builder.Configuration.GetConnectionString("DbConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:DbConnection before starting Postviora.");

builder.Services.AddDbContext<PostvioraDbContext>(options =>
{
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
    })
    .UseSnakeCaseNamingConvention();
});

// 6. JWT Authentication & Authorization
builder.Services.AddApiAuthentication(builder.Configuration);

// 7. Global Exception Handling & Problem Details
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 8. OpenAPI with Bearer Transformers
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    options.AddOperationTransformer<BearerSecurityOperationTransformer>();
});

var app = builder.Build();

// Explicitly opt in to creating the first administrator; no credentials are shipped in source.
var bootstrapEmail = app.Configuration["BootstrapAdmin:Email"];
var bootstrapPassword = app.Configuration["BootstrapAdmin:Password"];
if (!string.IsNullOrWhiteSpace(bootstrapEmail) || !string.IsNullOrWhiteSpace(bootstrapPassword))
{
    if (string.IsNullOrWhiteSpace(bootstrapEmail) || string.IsNullOrWhiteSpace(bootstrapPassword) || bootstrapPassword.Length < 12)
        throw new InvalidOperationException("Set both BootstrapAdmin values and use a password of at least 12 characters.");

    using var scope = app.Services.CreateScope();
    var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
    await authService.EnsureAdminUserAsync(bootstrapEmail, bootstrapPassword);
}
// 9. HTTP Pipeline
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Postviora API v1");
        options.RoutePrefix = "swagger";
    });

    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

app.UseStaticFiles();
app.UseCors("BlazorWasmOrigin");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

static void ConfigureSerializer(JsonSerializerOptions options)
{
    options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.PropertyNameCaseInsensitive = true;
    options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
}
