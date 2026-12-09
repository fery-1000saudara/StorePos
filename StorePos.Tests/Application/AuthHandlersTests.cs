using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Features.Auth.Commands.ChangePassword;
using StorePos.Application.Features.Auth.Commands.ConfirmEmail;
using StorePos.Application.Features.Auth.Commands.ForgotPassword;
using StorePos.Application.Features.Auth.Commands.Login;
using StorePos.Application.Features.Auth.Commands.Logout;
using StorePos.Application.Features.Auth.Commands.LogoutAll;
using StorePos.Application.Features.Auth.Commands.RefreshToken;
using StorePos.Application.Features.Auth.Commands.Register;
using StorePos.Application.Features.Auth.Commands.ResendVerification;
using StorePos.Application.Features.Auth.Commands.ResetPassword;
using StorePos.Application.Features.Auth.Queries.GetMe;
using StorePos.Domain.Constants;
using StorePos.Domain.Entities;
using StorePos.Infrastructure.Options;
using StorePos.Infrastructure.Persistence;
using StorePos.Infrastructure.Services;
using StorePos.Tests.Helpers;
using Xunit;

namespace StorePos.Tests.Application;

public class AuthHandlersTests
{
    private static TokenService CreateTokenService() => new(Options.Create(new JwtOptions
    {
        Issuer = "StorePos.Test",
        Audience = "StorePos.Test.Client",
        Key = "Unit_Test_Jwt_Secret_Key_At_Least_32_Characters!",
        AccessTokenMinutes = 15,
        RefreshTokenDays = 7
    }));

    private static async Task<User> SeedUserAsync(
        AppDbContext db,
        FakePasswordHasher hasher,
        string username = "cashier1",
        string email = "cashier1@storepos.local",
        string roleName = Roles.Cashier,
        bool isActive = true,
        bool emailConfirmed = true)
    {
        var role = await db.Roles.SingleAsync(r => r.Name == roleName);
        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            FullName = "Test User",
            PasswordHash = hasher.Hash("Password@123"),
            IsActive = isActive,
            EmailConfirmed = emailConfirmed,
            CreatedAt = now,
            UpdatedAt = now,
            UserRoles = [new UserRole { RoleId = role.Id, Role = role }]
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task Register_CreatesCashierUser_AndReturnsVerificationTokenInDevelopment()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        var handler = new RegisterCommandHandler(
            db, hasher, tokenService, new FakeEnvironmentInfo(true), NullLogger<RegisterCommandHandler>.Instance);

        var result = await handler.Handle(
            new RegisterCommand("newcashier", "NewCashier@StorePos.Local", "New Cashier", "Password@123"),
            CancellationToken.None);

        result.User.Username.Should().Be("newcashier");
        result.User.Email.Should().Be("newcashier@storepos.local");
        result.User.Roles.Should().ContainSingle(Roles.Cashier);
        result.User.EmailConfirmed.Should().BeFalse();
        result.VerificationToken.Should().NotBeNullOrWhiteSpace();

        var tokenInDb = await db.UserTokens.SingleAsync();
        tokenInDb.Type.Should().Be(UserTokenType.EmailVerification);
        tokenInDb.TokenHash.Should().Be(tokenService.Hash(result.VerificationToken!));
    }

    [Fact]
    public async Task Register_InProduction_HidesVerificationToken()
    {
        await using var db = TestDbFactory.CreateContext();
        var handler = new RegisterCommandHandler(
            db, new FakePasswordHasher(), CreateTokenService(), new FakeEnvironmentInfo(false), NullLogger<RegisterCommandHandler>.Instance);

        var result = await handler.Handle(
            new RegisterCommand("produser", "prod@storepos.local", "Prod User", "Password@123"),
            CancellationToken.None);

        result.VerificationToken.Should().BeNull();
    }

    [Fact]
    public async Task Register_DuplicateEmailOrUsername_Throws409()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        await SeedUserAsync(db, hasher, "cashier1", "cashier1@storepos.local");
        var handler = new RegisterCommandHandler(
            db, hasher, CreateTokenService(), new FakeEnvironmentInfo(true), NullLogger<RegisterCommandHandler>.Instance);

        var act = () => handler.Handle(
            new RegisterCommand("CASHIER1", "other@storepos.local", "Dup", "Password@123"),
            CancellationToken.None);

        var ex = await act.Should().ThrowAsync<AppException>();
        ex.Which.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task Login_WithUsernameOrEmail_IssuesTokensAndUpdatesLastLogin()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        await SeedUserAsync(db, hasher, "cashier1", "cashier1@storepos.local");
        var handler = new LoginCommandHandler(db, hasher, tokenService);

        var byEmail = await handler.Handle(
            new LoginCommand("CASHIER1@STOREPOS.LOCAL", "Password@123", "127.0.0.1"),
            CancellationToken.None);

        byEmail.AccessToken.Should().NotBeNullOrWhiteSpace();
        byEmail.RefreshToken.Should().NotBeNullOrWhiteSpace();
        byEmail.User.LastLoginAt.Should().NotBeNull();
        (await db.RefreshTokens.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Login_WrongPassword_Throws401_AndInactiveUser_Throws403()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        await SeedUserAsync(db, hasher, "active", "active@storepos.local", isActive: true);
        await SeedUserAsync(db, hasher, "inactive", "inactive@storepos.local", isActive: false);
        var handler = new LoginCommandHandler(db, hasher, tokenService);

        var wrongPass = () => handler.Handle(new LoginCommand("active", "WrongPass", null), CancellationToken.None);
        (await wrongPass.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(401);

        var inactive = () => handler.Handle(new LoginCommand("inactive", "Password@123", null), CancellationToken.None);
        (await inactive.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(403);
    }

    [Fact]
    public async Task RefreshToken_RotatesToken_AndReuseRevokesAllActiveSessions()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        await SeedUserAsync(db, hasher);

        var loginHandler = new LoginCommandHandler(db, hasher, tokenService);
        var login = await loginHandler.Handle(new LoginCommand("cashier1", "Password@123", null), CancellationToken.None);

        var refreshHandler = new RefreshTokenCommandHandler(db, tokenService, NullLogger<RefreshTokenCommandHandler>.Instance);
        var rotated = await refreshHandler.Handle(new RefreshTokenCommand(login.RefreshToken, null), CancellationToken.None);

        rotated.RefreshToken.Should().NotBe(login.RefreshToken);

        var oldEntity = await db.RefreshTokens.SingleAsync(rt => rt.TokenHash == tokenService.Hash(login.RefreshToken));
        oldEntity.RevokedAt.Should().NotBeNull();
        oldEntity.ReplacedByTokenHash.Should().Be(tokenService.Hash(rotated.RefreshToken));

        // Reuse old token -> revokes all active tokens for user
        var reuse = () => refreshHandler.Handle(new RefreshTokenCommand(login.RefreshToken, null), CancellationToken.None);
        (await reuse.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(401);

        var activeRemaining = await db.RefreshTokens.CountAsync(rt => rt.RevokedAt == null);
        activeRemaining.Should().Be(0);
    }

    [Fact]
    public async Task RefreshToken_Expired_Throws401()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        var user = await SeedUserAsync(db, hasher);

        var rawToken = tokenService.GenerateRandomToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenService.Hash(rawToken),
            CreatedAt = DateTime.UtcNow.AddDays(-10),
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await db.SaveChangesAsync();

        var handler = new RefreshTokenCommandHandler(db, tokenService, NullLogger<RefreshTokenCommandHandler>.Instance);
        var act = () => handler.Handle(new RefreshTokenCommand(rawToken, null), CancellationToken.None);

        (await act.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(401);
    }

    [Fact]
    public async Task Logout_And_LogoutAll_RevokeTokens()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        var user = await SeedUserAsync(db, hasher);
        var loginHandler = new LoginCommandHandler(db, hasher, tokenService);

        var s1 = await loginHandler.Handle(new LoginCommand("cashier1", "Password@123", null), CancellationToken.None);
        var s2 = await loginHandler.Handle(new LoginCommand("cashier1", "Password@123", null), CancellationToken.None);

        await new LogoutCommandHandler(db, tokenService).Handle(new LogoutCommand(s1.RefreshToken), CancellationToken.None);
        (await db.RefreshTokens.CountAsync(rt => rt.RevokedAt == null)).Should().Be(1);

        await new LogoutAllCommandHandler(db).Handle(new LogoutAllCommand(user.Id), CancellationToken.None);
        (await db.RefreshTokens.CountAsync(rt => rt.RevokedAt == null)).Should().Be(0);
    }

    [Fact]
    public async Task GetMe_ReturnsUser_OrThrows404WhenMissing()
    {
        await using var db = TestDbFactory.CreateContext();
        var user = await SeedUserAsync(db, new FakePasswordHasher());
        var handler = new GetMeQueryHandler(db);

        var dto = await handler.Handle(new GetMeQuery(user.Id), CancellationToken.None);
        dto.Id.Should().Be(user.Id);
        dto.Roles.Should().Contain(Roles.Cashier);

        var missing = () => handler.Handle(new GetMeQuery(Guid.NewGuid()), CancellationToken.None);
        (await missing.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task ChangePassword_ValidatesCurrentPassword_AndRevokesRefreshTokens()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        var user = await SeedUserAsync(db, hasher);
        await new LoginCommandHandler(db, hasher, tokenService)
            .Handle(new LoginCommand("cashier1", "Password@123", null), CancellationToken.None);

        var handler = new ChangePasswordCommandHandler(db, hasher);

        var wrongCurrent = () => handler.Handle(
            new ChangePasswordCommand(user.Id, "WrongPass", "NewPassword@123"),
            CancellationToken.None);
        (await wrongCurrent.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(400);

        await handler.Handle(
            new ChangePasswordCommand(user.Id, "Password@123", "NewPassword@123"),
            CancellationToken.None);

        var updated = await db.Users.SingleAsync(u => u.Id == user.Id);
        hasher.Verify("NewPassword@123", updated.PasswordHash).Should().BeTrue();
        (await db.RefreshTokens.CountAsync(rt => rt.RevokedAt == null)).Should().Be(0);
    }

    [Fact]
    public async Task ForgotAndResetPassword_WorksAndPreventsTokenReuse()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        var user = await SeedUserAsync(db, hasher);
        await new LoginCommandHandler(db, hasher, tokenService)
            .Handle(new LoginCommand("cashier1", "Password@123", null), CancellationToken.None);

        var forgotHandler = new ForgotPasswordCommandHandler(
            db, tokenService, new FakeEnvironmentInfo(true), NullLogger<ForgotPasswordCommandHandler>.Instance);

        var unknown = await forgotHandler.Handle(new ForgotPasswordCommand("nobody@storepos.local"), CancellationToken.None);
        unknown.DevToken.Should().BeNull();

        var forgot = await forgotHandler.Handle(new ForgotPasswordCommand(user.Email), CancellationToken.None);
        forgot.DevToken.Should().NotBeNullOrWhiteSpace();

        var resetHandler = new ResetPasswordCommandHandler(db, hasher, tokenService);
        await resetHandler.Handle(
            new ResetPasswordCommand(user.Email, forgot.DevToken!, "ResetPass@123"),
            CancellationToken.None);

        var updated = await db.Users.SingleAsync(u => u.Id == user.Id);
        hasher.Verify("ResetPass@123", updated.PasswordHash).Should().BeTrue();
        (await db.RefreshTokens.CountAsync(rt => rt.RevokedAt == null)).Should().Be(0);

        var reuse = () => resetHandler.Handle(
            new ResetPasswordCommand(user.Email, forgot.DevToken!, "Another@123"),
            CancellationToken.None);
        (await reuse.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task ConfirmEmail_And_ResendVerification_WorkAsExpected()
    {
        await using var db = TestDbFactory.CreateContext();
        var hasher = new FakePasswordHasher();
        var tokenService = CreateTokenService();
        var user = await SeedUserAsync(db, hasher, emailConfirmed: false);

        var resendHandler = new ResendVerificationCommandHandler(
            db, tokenService, new FakeEnvironmentInfo(true), NullLogger<ResendVerificationCommandHandler>.Instance);
        var first = await resendHandler.Handle(new ResendVerificationCommand(user.Email), CancellationToken.None);
        var second = await resendHandler.Handle(new ResendVerificationCommand(user.Email), CancellationToken.None);

        first.DevToken.Should().NotBeNullOrWhiteSpace();
        second.DevToken.Should().NotBeNullOrWhiteSpace();
        second.DevToken.Should().NotBe(first.DevToken);

        var confirmHandler = new ConfirmEmailCommandHandler(db, tokenService);
        var oldTokenAttempt = () => confirmHandler.Handle(
            new ConfirmEmailCommand(user.Email, first.DevToken!),
            CancellationToken.None);
        (await oldTokenAttempt.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(400);

        await confirmHandler.Handle(new ConfirmEmailCommand(user.Email, second.DevToken!), CancellationToken.None);
        (await db.Users.SingleAsync(u => u.Id == user.Id)).EmailConfirmed.Should().BeTrue();
    }
}
