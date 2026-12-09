using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Auth.Common;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Auth.Commands.ResendVerification;

public record ResendVerificationCommand(string Email) : IRequest<MessageResponse>;

public sealed class ResendVerificationCommandValidator : AbstractValidator<ResendVerificationCommand>
{
    public ResendVerificationCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

public sealed class ResendVerificationCommandHandler(
    IAppDbContext db,
    ITokenService tokenService,
    IEnvironmentInfo environment,
    ILogger<ResendVerificationCommandHandler> logger) : IRequestHandler<ResendVerificationCommand, MessageResponse>
{
    public async Task<MessageResponse> Handle(ResendVerificationCommand request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

        string? devToken = null;
        if (user is not null && user.IsActive && !user.EmailConfirmed)
        {
            var now = DateTime.UtcNow;
            await AuthTokenHelper.InvalidateUnusedUserTokensAsync(db, user.Id, UserTokenType.EmailVerification, now, ct);

            var rawToken = tokenService.GenerateRandomToken();
            db.UserTokens.Add(new UserToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = tokenService.Hash(rawToken),
                Type = UserTokenType.EmailVerification,
                CreatedAt = now,
                ExpiresAt = now.AddHours(24)
            });

            await db.SaveChangesAsync(ct);

            logger.LogInformation("Email verification token resent for {Email}: {Token}", email, rawToken);
            if (environment.IsDevelopment)
            {
                devToken = rawToken;
            }
        }

        return new MessageResponse(
            "If the account exists and is not yet verified, a verification token has been generated.",
            devToken);
    }
}
