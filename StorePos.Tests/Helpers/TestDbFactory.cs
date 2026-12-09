using Microsoft.EntityFrameworkCore;
using StorePos.Infrastructure.Persistence;

namespace StorePos.Tests.Helpers;

public static class TestDbFactory
{
    public static AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"StorePosUnit_{Guid.NewGuid()}")
            .Options;

        var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }
}
