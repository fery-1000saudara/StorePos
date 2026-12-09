using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;

namespace StorePos.Application.Features.Users.Commands.UpdateUser;

public record UpdateUserCommand(
    Guid Id,
    string FullName,
    string Email) : IRequest<UserDto>;

public sealed class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().Length(2, 100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

public sealed class UpdateUserCommandHandler(IAppDbContext db) : IRequestHandler<UpdateUserCommand, UserDto>
{
    public async Task<UserDto> Handle(UpdateUserCommand request, CancellationToken ct)
    {
        var user = await db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .SingleOrDefaultAsync(u => u.Id == request.Id, ct);

        if (user is null)
        {
            throw new AppException(404, "User not found.");
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var emailConflict = await db.Users.AnyAsync(u => u.Id != request.Id && u.Email == email, ct);
        if (emailConflict)
        {
            throw new AppException(409, "Email is already in use.");
        }

        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        return UserMappings.ToDto(user);
    }
}
