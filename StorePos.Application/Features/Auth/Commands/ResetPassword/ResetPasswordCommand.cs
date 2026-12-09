using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Auth.Common;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Auth.Commands.ResetPassword;

public record ResetPasswordCommand(
    string Email,
    string Token,
    string NewPassword) : IRequest<MessageResponse>;

public sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().Length(8, 128);
    }
}

public sealed class ResetPasswordCommandHandler(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService) : IRequestHandler<ResetPasswordCommand, MessageResponse>
{
    public async Task<MessageResponse> Handle(ResetPasswordCommand request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var tokenHash = tokenService.Hash(request.Token);
        var now = DateTime.UtcNow;

        var userToken = await db.UserTokens
            .Include(ut => ut.User)
            .SingleOrDefaultAsync(
                ut => ut.TokenHash == tokenHash &&
                      ut.Type == UserTokenType.PasswordReset &&
                      ut.User.Email == email,
                ct);

        if (userToken is null || userToken.UsedAt is not null || userToken.ExpiresAt <= now)
        {
            throw new AppException(400, "Invalid or expired password reset token.");
        }

        userToken.UsedAt = now;
        userToken.User.PasswordHash = passwordHasher.Hash(request.NewPassword);
        userToken.User.UpdatedAt = now;

        await AuthTokenHelper.RevokeAllActiveRefreshTokensAsync(db, userToken.UserId, now, ct);
        await db.SaveChangesAsync(ct);

        return new MessageResponse("Password has been reset successfully.");
    }
}
