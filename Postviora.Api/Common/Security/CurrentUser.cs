using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Postviora.Api.Common.Security;

public interface ICurrentUser
{
    Guid? Id { get; }
    string? Email { get; }
    string? Name { get; }
    bool IsAuthenticated { get; }
}

public class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public Guid? Id
    {
        get
        {
            var value = User?.FindFirstValue(JwtRegisteredClaimNames.Sub)
                        ?? User?.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public string? Email => User?.FindFirstValue(ClaimTypes.Email) ?? User?.FindFirstValue(JwtRegisteredClaimNames.Email);

    public string? Name => User?.FindFirstValue(ClaimTypes.Name) ?? User?.FindFirstValue("name");

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;
}
