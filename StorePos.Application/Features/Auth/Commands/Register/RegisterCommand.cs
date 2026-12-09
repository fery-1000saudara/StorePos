using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Auth.Common;
using StorePos.Domain.Constants;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Auth.Commands.Register;

public record RegisterCommand(
    string Username,
    string Email,
    string FullName,
    string Password) : IRequest<RegisterResponse>;

public sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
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

public sealed class RegisterCommandHandler(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IEnvironmentInfo environment,
    ILogger<RegisterCommandHandler> logger) : IRequestHandler<RegisterCommand, RegisterResponse>
{
    public async Task<RegisterResponse> Handle(RegisterCommand request, CancellationToken ct)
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

        var cashierRole = await db.Roles.SingleAsync(r => r.Name == Roles.Cashier, ct);
        var now = DateTime.UtcNow;

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            FullName = fullName,
            PasswordHash = passwordHasher.Hash(request.Password),
            IsActive = true,
            EmailConfirmed = false,
            CreatedAt = now,
            UpdatedAt = now,
            UserRoles = [new UserRole { RoleId = cashierRole.Id, Role = cashierRole }]
        };

        var rawVerificationToken = tokenService.GenerateRandomToken();
        db.UserTokens.Add(new UserToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenService.Hash(rawVerificationToken),
            Type = UserTokenType.EmailVerification,
            CreatedAt = now,
            ExpiresAt = now.AddHours(24)
        });

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Email verification token generated for user {Email}: {Token}",
            email,
            rawVerificationToken);

        return new RegisterResponse(
            "Registration successful. Please verify your email.",
            UserMappings.ToDto(user, [cashierRole.Name]),
            environment.IsDevelopment ? rawVerificationToken : null);
    }
}
