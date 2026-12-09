using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Features.Auth.Common;

namespace StorePos.Application.Features.Auth.Commands.Login;

public record LoginCommand(
    string UsernameOrEmail,
    string Password,
    string? IpAddress) : IRequest<AuthResponse>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.UsernameOrEmail)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(x => x.Password)
            .NotEmpty();
    }
}

public sealed class LoginCommandHandler(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    ITokenService tokenService) : IRequestHandler<LoginCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(LoginCommand request, CancellationToken ct)
    {
        var normalized = request.UsernameOrEmail.Trim().ToLowerInvariant();

        var user = await db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .SingleOrDefaultAsync(
                u => u.Email == normalized || u.Username.ToLower() == normalized,
                ct);

        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new AppException(401, "Invalid username/email or password.");
        }

        if (!user.IsActive)
        {
            throw new AppException(403, "User account is deactivated.");
        }

        var now = DateTime.UtcNow;
        user.LastLoginAt = now;
        user.UpdatedAt = now;

        var (authResponse, refreshEntity) = AuthTokenHelper.IssueTokens(user, request.IpAddress, now, tokenService);
        db.RefreshTokens.Add(refreshEntity);
        await db.SaveChangesAsync(ct);

        return authResponse;
    }
}
