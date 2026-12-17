using FluentValidation;

namespace Postviora.Client.Services.SocialAccounts;

public sealed class CreateSocialAccountRequest
{
    public string Platform { get; set; } = "facebook";
    public string AccountType { get; set; } = "page"; // "page" or "profile"
    public string AccountName { get; set; } = string.Empty;
    public string? Username { get; set; }
    public string PlatformAccountId { get; set; } = string.Empty;
    public string AccessToken { get; set; } = string.Empty;
}

public class CreateSocialAccountRequestValidator : AbstractValidator<CreateSocialAccountRequest>
{
    public CreateSocialAccountRequestValidator()
    {
        RuleFor(x => x.Platform)
            .NotEmpty().WithMessage("Platform is required (e.g. facebook, instagram).");

        RuleFor(x => x.AccountName)
            .NotEmpty().WithMessage("Account or Page display name is required.");

        RuleFor(x => x.PlatformAccountId)
            .NotEmpty().WithMessage("Page ID or Account ID is required.");

        RuleFor(x => x.AccessToken)
            .NotEmpty().WithMessage("Access token is required.");
    }
}

public sealed class UpdateSocialAccountRequest
{
    public string AccountName { get; set; } = string.Empty;
    public string? Username { get; set; }
    public string PlatformAccountId { get; set; } = string.Empty;
    public string? AccessToken { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateSocialAccountRequestValidator : AbstractValidator<UpdateSocialAccountRequest>
{
    public UpdateSocialAccountRequestValidator()
    {
        RuleFor(x => x.AccountName)
            .NotEmpty().WithMessage("Account or Page display name is required.");

        RuleFor(x => x.PlatformAccountId)
            .NotEmpty().WithMessage("Page ID or Account ID is required.");
    }
}

public sealed class GetAllSocialAccountsRequest
{
    public string? Platform { get; set; }
    public bool? IsActive { get; set; }
    public string? Search { get; set; }
}

public sealed class TestSocialAccountConnectionRequest
{
    public string Platform { get; set; } = "facebook";
    public string? PlatformAccountId { get; set; }
    public string AccessToken { get; set; } = string.Empty;
}

public class TestSocialAccountConnectionRequestValidator : AbstractValidator<TestSocialAccountConnectionRequest>
{
    public TestSocialAccountConnectionRequestValidator()
    {
        RuleFor(x => x.AccessToken)
            .NotEmpty().WithMessage("Access token is required to test connection.");
    }
}

public sealed class TestSocialAccountConnectionResponse
{
    public bool IsValid { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? ResolvedPageId { get; init; }
    public string? ResolvedPageName { get; init; }
    public string? PermanentAccessToken { get; init; }
    public bool IsPermanentToken { get; init; }
}

public sealed class SocialAccountResponse
{
    public Guid Id { get; init; }
    public string Platform { get; init; } = string.Empty;
    public string PlatformAccountId { get; init; } = string.Empty;
    public string AccountName { get; init; } = string.Empty;
    public string? Username { get; init; }
    public string AccessTokenPreview { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public string? MetadataJson { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}
