using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Users.Common;
using StorePos.Domain.Constants;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Users.Commands.SetUserRoles;

public record SetUserRolesCommand(
    Guid Id,
    Guid CurrentAdminId,
    List<string> Roles) : IRequest<UserDto>;

public sealed class SetUserRolesCommandValidator : AbstractValidator<SetUserRolesCommand>
{
    public SetUserRolesCommandValidator()
    {
        RuleFor(x => x.Roles).NotEmpty();
    }
}

public sealed class SetUserRolesCommandHandler(IAppDbContext db) : IRequestHandler<SetUserRolesCommand, UserDto>
{
    public async Task<UserDto> Handle(SetUserRolesCommand request, CancellationToken ct)
    {
        var roles = await RoleResolver.ResolveRolesAsync(db, request.Roles, ct);

        if (request.Id == request.CurrentAdminId && !roles.Any(r => r.Name == Roles.Admin))
        {
            throw new AppException(400, "You cannot remove your own Admin role.");
        }

        var user = await db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .SingleOrDefaultAsync(u => u.Id == request.Id, ct);

        if (user is null)
        {
            throw new AppException(404, "User not found.");
        }

        user.UserRoles.Clear();
        foreach (var role in roles)
        {
            user.UserRoles.Add(new UserRole
            {
                UserId = user.Id,
                RoleId = role.Id,
                Role = role
            });
        }

        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return UserMappings.ToDto(user);
    }
}
