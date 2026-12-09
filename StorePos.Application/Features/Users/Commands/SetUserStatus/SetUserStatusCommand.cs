using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Auth.Common;

namespace StorePos.Application.Features.Users.Commands.SetUserStatus;

public record SetUserStatusCommand(
    Guid Id,
    Guid CurrentAdminId,
    bool IsActive) : IRequest<UserDto>;

public sealed class SetUserStatusCommandHandler(IAppDbContext db) : IRequestHandler<SetUserStatusCommand, UserDto>
{
    public async Task<UserDto> Handle(SetUserStatusCommand request, CancellationToken ct)
    {
        if (request.Id == request.CurrentAdminId && !request.IsActive)
        {
            throw new AppException(400, "You cannot deactivate your own account.");
        }

        var user = await db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .SingleOrDefaultAsync(u => u.Id == request.Id, ct);

        if (user is null)
        {
            throw new AppException(404, "User not found.");
        }

        var now = DateTime.UtcNow;
        user.IsActive = request.IsActive;
        user.UpdatedAt = now;

        if (!request.IsActive)
        {
            await AuthTokenHelper.RevokeAllActiveRefreshTokensAsync(db, request.Id, now, ct);
        }

        await db.SaveChangesAsync(ct);

        return UserMappings.ToDto(user);
    }
}
