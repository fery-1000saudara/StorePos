using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Features.Users.Commands.CreateUser;
using StorePos.Application.Features.Users.Commands.SetUserRoles;
using StorePos.Application.Features.Users.Commands.SetUserStatus;
using StorePos.Application.Features.Users.Commands.UpdateUser;
using StorePos.Application.Features.Users.Queries.GetRoles;
using StorePos.Application.Features.Users.Queries.GetUserById;
using StorePos.Application.Features.Users.Queries.GetUsers;
using StorePos.Domain.Constants;
using StorePos.Domain.Entities;
using StorePos.Infrastructure.Persistence;
using StorePos.Tests.Helpers;
using Xunit;

namespace StorePos.Tests.Application;

public class UserHandlersTests
{
    private static async Task<User> SeedUserAsync(
        AppDbContext db,
        string username,
        string email,
        string roleName = Roles.Cashier)
    {
        var role = await db.Roles.SingleAsync(r => r.Name == roleName);
        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            FullName = $"{username} Full",
            PasswordHash = "HASH:Password@123",
            IsActive = true,
            EmailConfirmed = true,
            CreatedAt = now,
            UpdatedAt = now,
            UserRoles = [new UserRole { RoleId = role.Id, Role = role }]
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task GetUsers_SupportsPagingAndSearch()
    {
        await using var db = TestDbFactory.CreateContext();
        await SeedUserAsync(db, "alice", "alice@storepos.local");
        await SeedUserAsync(db, "bob", "bob@storepos.local");
        await SeedUserAsync(db, "charlie", "charlie@storepos.local");

        var handler = new GetUsersQueryHandler(db);
        var paged = await handler.Handle(new GetUsersQuery(1, 2, null), CancellationToken.None);
        paged.Items.Should().HaveCount(2);
        paged.TotalCount.Should().Be(3);
        paged.TotalPages.Should().Be(2);

        var filtered = await handler.Handle(new GetUsersQuery(1, 10, "BOB"), CancellationToken.None);
        filtered.Items.Should().ContainSingle(u => u.Username == "bob");
    }

    [Fact]
    public async Task GetUserById_And_GetRoles_Work()
    {
        await using var db = TestDbFactory.CreateContext();
        var user = await SeedUserAsync(db, "alice", "alice@storepos.local", Roles.Manager);

        var byId = await new GetUserByIdQueryHandler(db).Handle(new GetUserByIdQuery(user.Id), CancellationToken.None);
        byId.Roles.Should().ContainSingle(Roles.Manager);

        var missing = () => new GetUserByIdQueryHandler(db).Handle(new GetUserByIdQuery(Guid.NewGuid()), CancellationToken.None);
        (await missing.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(404);

        var roles = await new GetRolesQueryHandler(db).Handle(new GetRolesQuery(), CancellationToken.None);
        roles.Should().Equal(Roles.Admin, Roles.Manager, Roles.Cashier);
    }

    [Fact]
    public async Task CreateUser_ValidatesUniquenessAndRoles()
    {
        await using var db = TestDbFactory.CreateContext();
        var handler = new CreateUserCommandHandler(db, new FakePasswordHasher());

        var created = await handler.Handle(
            new CreateUserCommand("manager1", "Manager1@StorePos.Local", "Manager One", "Password@123", ["manager"]),
            CancellationToken.None);

        created.Roles.Should().ContainSingle(Roles.Manager);
        created.Email.Should().Be("manager1@storepos.local");

        var duplicate = () => handler.Handle(
            new CreateUserCommand("manager1", "other@storepos.local", "Dup", "Password@123"),
            CancellationToken.None);
        (await duplicate.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(409);

        var badRole = () => handler.Handle(
            new CreateUserCommand("other", "other@storepos.local", "Other", "Password@123", ["SuperGod"]),
            CancellationToken.None);
        (await badRole.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task UpdateUser_UpdatesDetailsAndChecksEmailConflict()
    {
        await using var db = TestDbFactory.CreateContext();
        var u1 = await SeedUserAsync(db, "u1", "u1@storepos.local");
        await SeedUserAsync(db, "u2", "u2@storepos.local");
        var handler = new UpdateUserCommandHandler(db);

        var updated = await handler.Handle(new UpdateUserCommand(u1.Id, "U1 Updated", "U1.NEW@StorePos.Local"), CancellationToken.None);
        updated.FullName.Should().Be("U1 Updated");
        updated.Email.Should().Be("u1.new@storepos.local");

        var conflict = () => handler.Handle(new UpdateUserCommand(u1.Id, "U1", "u2@storepos.local"), CancellationToken.None);
        (await conflict.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(409);
    }

    [Fact]
    public async Task SetUserStatus_RevokesTokensOnDeactivate_AndBlocksSelfDeactivation()
    {
        await using var db = TestDbFactory.CreateContext();
        var admin = await SeedUserAsync(db, "admin", "admin@storepos.local", Roles.Admin);
        var cashier = await SeedUserAsync(db, "cashier", "cashier@storepos.local", Roles.Cashier);

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = cashier.Id,
            TokenHash = "somehash",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(1)
        });
        await db.SaveChangesAsync();

        var handler = new SetUserStatusCommandHandler(db);

        var selfDeactivate = () => handler.Handle(new SetUserStatusCommand(admin.Id, admin.Id, false), CancellationToken.None);
        (await selfDeactivate.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(400);

        var result = await handler.Handle(new SetUserStatusCommand(cashier.Id, admin.Id, false), CancellationToken.None);
        result.IsActive.Should().BeFalse();
        (await db.RefreshTokens.CountAsync(rt => rt.RevokedAt == null)).Should().Be(0);
    }

    [Fact]
    public async Task SetUserRoles_ReplacesRoles_AndBlocksRemovingOwnAdminRole()
    {
        await using var db = TestDbFactory.CreateContext();
        var admin = await SeedUserAsync(db, "admin", "admin@storepos.local", Roles.Admin);
        var user = await SeedUserAsync(db, "user", "user@storepos.local", Roles.Cashier);
        var handler = new SetUserRolesCommandHandler(db);

        var selfRemove = () => handler.Handle(new SetUserRolesCommand(admin.Id, admin.Id, [Roles.Manager]), CancellationToken.None);
        (await selfRemove.Should().ThrowAsync<AppException>()).Which.StatusCode.Should().Be(400);

        var updated = await handler.Handle(new SetUserRolesCommand(user.Id, admin.Id, [Roles.Manager, Roles.Cashier]), CancellationToken.None);
        updated.Roles.Should().BeEquivalentTo(Roles.Manager, Roles.Cashier);
    }
}
