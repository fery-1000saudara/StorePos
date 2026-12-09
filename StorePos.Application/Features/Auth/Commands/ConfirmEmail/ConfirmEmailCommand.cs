using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Auth.Commands.ConfirmEmail;

public record ConfirmEmailCommand(string Email, string Token) : IRequest<MessageResponse>;

public sealed class ConfirmEmailCommandValidator : AbstractValidator<ConfirmEmailCommand>
{
    public ConfirmEmailCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Token).NotEmpty();
    }
}

public sealed class ConfirmEmailCommandHandler(
    IAppDbContext db,
    ITokenService tokenService) : IRequestHandler<ConfirmEmailCommand, MessageResponse>
{
    public async Task<MessageResponse> Handle(ConfirmEmailCommand request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var tokenHash = tokenService.Hash(request.Token);
        var now = DateTime.UtcNow;

        var userToken = await db.UserTokens
            .Include(ut => ut.User)
            .SingleOrDefaultAsync(
                ut => ut.TokenHash == tokenHash &&
                      ut.Type == UserTokenType.EmailVerification &&
                      ut.User.Email == email,
                ct);

        if (userToken is null || userToken.UsedAt is not null || userToken.ExpiresAt <= now)
        {
            throw new AppException(400, "Invalid or expired email verification token.");
        }

        userToken.UsedAt = now;
        userToken.User.EmailConfirmed = true;
        userToken.User.UpdatedAt = now;

        await db.SaveChangesAsync(ct);

        return new MessageResponse("Email confirmed successfully.");
    }
}
