using System.Security.Cryptography;
using System.Text;
using Postviora.Api.Common.Entities;
using Postviora.Api.Common.Exceptions;
using Postviora.Api.Common.Security;
using Postviora.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Postviora.Api.Features.Auth;

public class AuthService(
    PostvioraDbContext dbContext,
    JwtTokenIssuer tokenIssuer,
    IPasswordHasher<User> passwordHasher)
{
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (!user.Active)
        {
            throw new ForbiddenException("This account is deactivated. Contact your administrator.");
        }

        if (string.IsNullOrEmpty(user.PasswordHash))
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            user.AccessFailedCount++;
            await dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedException("Invalid email or password.");
        }

        user.AccessFailedCount = 0;
        user.LastLoginAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        var tokenResult = tokenIssuer.Create(user);
        var refreshToken = await CreateAndStoreRefreshTokenAsync(user.Id, null, cancellationToken);

        return new AuthResponse
        {
            AccessToken = tokenResult.AccessToken,
            RefreshToken = refreshToken,
            ExpiresAt = tokenResult.ExpiresAt,
            User = new UserSummaryResponse
            {
                Id = user.Id,
                Name = $"{user.FirstName} {user.LastName}".Trim(),
                Email = user.Email,
                IsAdmin = user.IsAdmin
            }
        };
    }

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var tokenHash = HashToken(request.RefreshToken);
        var existingToken = await dbContext.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

        if (existingToken is null || !existingToken.IsActive)
        {
            throw new UnauthorizedException("Invalid or expired refresh token.");
        }

        if (!existingToken.User.Active)
        {
            throw new ForbiddenException("Account is inactive.");
        }

        var newRefreshToken = await CreateAndStoreRefreshTokenAsync(existingToken.UserId, existingToken, cancellationToken);
        var tokenResult = tokenIssuer.Create(existingToken.User);

        return new AuthResponse
        {
            AccessToken = tokenResult.AccessToken,
            RefreshToken = newRefreshToken,
            ExpiresAt = tokenResult.ExpiresAt,
            User = new UserSummaryResponse
            {
                Id = existingToken.User.Id,
                Name = $"{existingToken.User.FirstName} {existingToken.User.LastName}".Trim(),
                Email = existingToken.User.Email,
                IsAdmin = existingToken.User.IsAdmin
            }
        };
    }

    public async Task<CurrentUserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User profile not found.");

        return new CurrentUserResponse
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Name = $"{user.FirstName} {user.LastName}".Trim(),
            Email = user.Email,
            Phone = user.Phone,
            AvatarUrl = user.AvatarUrl,
            IsAdmin = user.IsAdmin,
            Active = user.Active
        };
    }

    public async Task<LogoutResponse> LogoutAsync(Guid userId, LogoutRequest request, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var hash = HashToken(request.RefreshToken);
            var token = await dbContext.RefreshTokens
                .FirstOrDefaultAsync(rt => rt.UserId == userId && rt.TokenHash == hash, cancellationToken);

            if (token != null)
            {
                token.RevokedAt = DateTimeOffset.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        return new LogoutResponse { Success = true, Message = "Logged out successfully." };
    }

    public async Task EnsureAdminUserAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var admin = await dbContext.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (admin == null)
        {
            var newAdmin = new User
            {
                Email = normalizedEmail,
                FirstName = "System",
                LastName = "Admin",
                IsAdmin = true,
                Active = true,
                SecurityStamp = Guid.NewGuid().ToString("N")
            };
            newAdmin.PasswordHash = passwordHasher.HashPassword(newAdmin, password);
            dbContext.Users.Add(newAdmin);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<string> CreateAndStoreRefreshTokenAsync(Guid userId, RefreshToken? oldToken, CancellationToken cancellationToken)
    {
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var tokenHash = HashToken(rawToken);

        if (oldToken != null)
        {
            oldToken.RevokedAt = DateTimeOffset.UtcNow;
            oldToken.ReplacedByTokenHash = tokenHash;
        }

        var refreshToken = new RefreshToken
        {
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.RefreshTokens.Add(refreshToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return rawToken;
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
