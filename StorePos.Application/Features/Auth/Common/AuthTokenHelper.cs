using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Auth.Common;

internal static class AuthTokenHelper
{
    public static (AuthResponse Response, RefreshToken RefreshEntity) IssueTokens(
        User user,
        string? ipAddress,
        DateTime now,
        ITokenService tokenService)
    {
        var roles = user.UserRoles.Select(ur => ur.Role.Name).Order().ToArray();
        var (accessToken, accessExpiresAt) = tokenService.CreateAccessToken(user, roles);

        var rawRefreshToken = tokenService.GenerateRandomToken();
        var refreshExpiresAt = now.AddDays(tokenService.RefreshTokenDays);

        var refreshEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenService.Hash(rawRefreshToken),
            CreatedAt = now,
            ExpiresAt = refreshExpiresAt,
            CreatedByIp = ipAddress
        };

        var response = new AuthResponse(
            accessToken,
            accessExpiresAt,
            rawRefreshToken,
            refreshExpiresAt,
            UserMappings.ToDto(user, roles));

        return (response, refreshEntity);
    }

    public static async Task RevokeAllActiveRefreshTokensAsync(
        IAppDbContext db,
        Guid userId,
        DateTime now,
        CancellationToken ct)
    {
        var activeTokens = await db.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null && rt.ExpiresAt > now)
            .ToListAsync(ct);

        foreach (var token in activeTokens)
        {
            token.RevokedAt = now;
        }
    }

    public static async Task InvalidateUnusedUserTokensAsync(
        IAppDbContext db,
        Guid userId,
        UserTokenType type,
        DateTime now,
        CancellationToken ct)
    {
        var unused = await db.UserTokens
            .Where(ut => ut.UserId == userId && ut.Type == type && ut.UsedAt == null && ut.ExpiresAt > now)
            .ToListAsync(ct);

        foreach (var token in unused)
        {
            token.UsedAt = now;
        }
    }
}
