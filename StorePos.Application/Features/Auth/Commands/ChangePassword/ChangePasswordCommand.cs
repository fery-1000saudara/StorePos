using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Auth.Common;

namespace StorePos.Application.Features.Auth.Commands.ChangePassword;

public record ChangePasswordCommand(
    Guid UserId,
    string CurrentPassword,
    string NewPassword) : IRequest<MessageResponse>;

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().Length(8, 128);
    }
}

public sealed class ChangePasswordCommandHandler(
    IAppDbContext db,
    IPasswordHasher passwordHasher) : IRequestHandler<ChangePasswordCommand, MessageResponse>
{
    public async Task<MessageResponse> Handle(ChangePasswordCommand request, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == request.UserId, ct);
        if (user is null)
        {
            throw new AppException(404, "User not found.");
        }

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new AppException(400, "Current password is incorrect.");
        }

        var now = DateTime.UtcNow;
        user.PasswordHash = passwordHasher.Hash(request.NewPassword);
        user.UpdatedAt = now;

        await AuthTokenHelper.RevokeAllActiveRefreshTokensAsync(db, user.Id, now, ct);
        await db.SaveChangesAsync(ct);

        return new MessageResponse("Password changed successfully. Please sign in again.");
    }
}
