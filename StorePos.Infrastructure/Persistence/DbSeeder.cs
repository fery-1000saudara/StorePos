using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StorePos.Application.Common.Interfaces;
using StorePos.Domain.Constants;
using StorePos.Domain.Entities;

namespace StorePos.Infrastructure.Persistence;

public static class DbSeeder
{
    private const string AdminUsername = "admin";
    private const string AdminEmail = "admin@storepos.local";
    private const string AdminPassword = "Admin@12345";
    private const string AdminFullName = "Administrator";

    public static async Task SeedAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        var hasAdmin = await db.UserRoles
            .AnyAsync(ur => ur.Role.Name == Roles.Admin);

        if (hasAdmin)
        {
            return;
        }

        var adminRole = await db.Roles.SingleAsync(r => r.Name == Roles.Admin);
        var now = DateTime.UtcNow;

        var admin = new User
        {
            Id = Guid.NewGuid(),
            Username = AdminUsername,
            Email = AdminEmail,
            FullName = AdminFullName,
            PasswordHash = passwordHasher.Hash(AdminPassword),
            IsActive = true,
            EmailConfirmed = true,
            CreatedAt = now,
            UpdatedAt = now,
            UserRoles =
            [
                new UserRole { RoleId = adminRole.Id }
            ]
        };

        db.Users.Add(admin);
        await db.SaveChangesAsync();

        logger.LogInformation("Seeded initial Admin user '{Username}' ({Email}).", AdminUsername, AdminEmail);
    }
}
