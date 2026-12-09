using FluentAssertions;
using StorePos.Infrastructure.Services;
using Xunit;

namespace StorePos.Tests.Infrastructure;

public class BCryptPasswordHasherTests
{
    [Fact]
    public void HashAndVerify_WorksForValidAndInvalidPasswords()
    {
        var hasher = new BCryptPasswordHasher();

        var hash = hasher.Hash("Admin@12345");

        hash.Should().NotBe("Admin@12345");
        hash.Should().StartWith("$2");
        hasher.Verify("Admin@12345", hash).Should().BeTrue();
        hasher.Verify("WrongPassword", hash).Should().BeFalse();
    }
}
