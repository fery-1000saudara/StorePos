using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Auth.Common;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Auth.Commands.ForgotPassword;

public record ForgotPasswordCommand(string Email) : IRequest<MessageResponse>;

public sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

public sealed class ForgotPasswordCommandHandler(
    IAppDbContext db,
    ITokenService tokenService,
    IEnvironmentInfo environment,
    ILogger<ForgotPasswordCommandHandler> logger) : IRequestHandler<ForgotPasswordCommand, MessageResponse>
{
    public async Task<MessageResponse> Handle(ForgotPasswordCommand request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

        string? devToken = null;
        if (user is not null && user.IsActive)
        {
            var now = DateTime.UtcNow;
            await AuthTokenHelper.InvalidateUnusedUserTokensAsync(db, user.Id, UserTokenType.PasswordReset, now, ct);

            var rawToken = tokenService.GenerateRandomToken();
            db.UserTokens.Add(new UserToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = tokenService.Hash(rawToken),
                Type = UserTokenType.PasswordReset,
                CreatedAt = now,
                ExpiresAt = now.AddHours(1)
            });

            await db.SaveChangesAsync(ct);

            logger.LogInformation("Password reset token generated for {Email}: {Token}", email, rawToken);
            if (environment.IsDevelopment)
            {
                devToken = rawToken;
            }
        }

        return new MessageResponse(
            "If an account with that email exists, a password reset token has been generated.",
            devToken);
    }
}
