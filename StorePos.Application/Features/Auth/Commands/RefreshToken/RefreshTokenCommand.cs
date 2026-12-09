using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Features.Auth.Common;

namespace StorePos.Application.Features.Auth.Commands.RefreshToken;

public record RefreshTokenCommand(
    string RefreshToken,
    string? IpAddress) : IRequest<AuthResponse>;

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public sealed class RefreshTokenCommandHandler(
    IAppDbContext db,
    ITokenService tokenService,
    ILogger<RefreshTokenCommandHandler> logger) : IRequestHandler<RefreshTokenCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RefreshTokenCommand request, CancellationToken ct)
    {
        var tokenHash = tokenService.Hash(request.RefreshToken);
        var existingToken = await db.RefreshTokens
            .Include(rt => rt.User)
            .ThenInclude(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .SingleOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

        if (existingToken is null)
        {
            throw new AppException(401, "Invalid refresh token.");
        }

        var now = DateTime.UtcNow;

        if (existingToken.RevokedAt is not null)
        {
            await AuthTokenHelper.RevokeAllActiveRefreshTokensAsync(db, existingToken.UserId, now, ct);
            await db.SaveChangesAsync(ct);
            logger.LogWarning("Refresh token reuse detected for user {UserId}. All active sessions revoked.", existingToken.UserId);
            throw new AppException(401, "Refresh token reuse detected. All sessions have been revoked.");
        }

        if (existingToken.ExpiresAt <= now)
        {
            throw new AppException(401, "Refresh token has expired.");
        }

        if (!existingToken.User.IsActive)
        {
            throw new AppException(403, "User account is deactivated.");
        }

        var (authResponse, newRefreshEntity) = AuthTokenHelper.IssueTokens(existingToken.User, request.IpAddress, now, tokenService);
        existingToken.RevokedAt = now;
        existingToken.ReplacedByTokenHash = newRefreshEntity.TokenHash;

        db.RefreshTokens.Add(newRefreshEntity);
        await db.SaveChangesAsync(ct);

        return authResponse;
    }
}
