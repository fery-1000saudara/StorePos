using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Users.Common;
using StorePos.Domain.Constants;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Users.Commands.CreateUser;

public record CreateUserCommand(
    string Username,
    string Email,
    string FullName,
    string Password,
    List<string>? Roles = null,
    bool IsActive = true,
    bool EmailConfirmed = true) : IRequest<UserDto>;

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty()
            .Length(3, 50)
            .Matches(@"^[a-zA-Z0-9._-]+$")
            .WithMessage("Username may only contain letters, numbers, dots, underscores, and hyphens.");

        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(x => x.FullName)
            .NotEmpty()
            .Length(2, 100);

        RuleFor(x => x.Password)
            .NotEmpty()
            .Length(8, 128);
    }
}

public sealed class CreateUserCommandHandler(
    IAppDbContext db,
    IPasswordHasher passwordHasher) : IRequestHandler<CreateUserCommand, UserDto>
{
    public async Task<UserDto> Handle(CreateUserCommand request, CancellationToken ct)
    {
        var username = request.Username.Trim();
        var normalizedUsername = username.ToLowerInvariant();
        var email = request.Email.Trim().ToLowerInvariant();
        var fullName = request.FullName.Trim();

        var exists = await db.Users.AnyAsync(
            u => u.Email == email || u.Username.ToLower() == normalizedUsername,
            ct);

        if (exists)
        {
            throw new AppException(409, "Username or email is already registered.");
        }

        var requestedRoles = request.Roles is { Count: > 0 } ? request.Roles : [Roles.Cashier];
        var roles = await RoleResolver.ResolveRolesAsync(db, requestedRoles, ct);

        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            FullName = fullName,
            PasswordHash = passwordHasher.Hash(request.Password),
            IsActive = request.IsActive,
            EmailConfirmed = request.EmailConfirmed,
            CreatedAt = now,
            UpdatedAt = now,
            UserRoles = roles.Select(r => new UserRole { RoleId = r.Id, Role = r }).ToList()
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        return UserMappings.ToDto(user);
    }
}
