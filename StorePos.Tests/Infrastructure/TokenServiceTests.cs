using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StorePos.Domain.Entities;
using StorePos.Infrastructure.Options;
using StorePos.Infrastructure.Services;
using Xunit;

namespace StorePos.Tests.Infrastructure;

public class TokenServiceTests
{
    private const string SecretKey = "Unit_Test_Jwt_Secret_Key_At_Least_32_Characters!";

    private static TokenService CreateService() => new(Options.Create(new JwtOptions
    {
        Issuer = "StorePos.Test",
        Audience = "StorePos.Test.Client",
        Key = SecretKey,
        AccessTokenMinutes = 15,
        RefreshTokenDays = 7
    }));

    [Fact]
    public async Task CreateAccessToken_ContainsExpectedClaims_AndValidatesRolesWithMapInboundClaimsFalse()
    {
        var service = CreateService();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "admin",
            Email = "admin@storepos.local"
        };

        var (token, expiresAt) = service.CreateAccessToken(user, ["Admin", "Manager"]);

        token.Should().NotBeNullOrWhiteSpace();
        expiresAt.Should().BeAfter(DateTime.UtcNow.AddMinutes(14));

        var handler = new JsonWebTokenHandler { MapInboundClaims = false };
        var validation = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = "StorePos.Test",
            ValidAudience = "StorePos.Test.Client",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SecretKey)),
            NameClaimType = JwtRegisteredClaimNames.UniqueName,
            RoleClaimType = ClaimTypes.Role
        });

        validation.IsValid.Should().BeTrue();
        var principal = new ClaimsPrincipal(validation.ClaimsIdentity);
        principal.Identity!.Name.Should().Be("admin");
        principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value.Should().Be(user.Id.ToString());
        principal.FindFirst(JwtRegisteredClaimNames.Email)?.Value.Should().Be("admin@storepos.local");
        principal.IsInRole("Admin").Should().BeTrue();
        principal.IsInRole("Manager").Should().BeTrue();
        principal.IsInRole("Cashier").Should().BeFalse();
    }

    [Fact]
    public void GenerateRandomToken_And_Hash_BehaveDeterministicallyAndUniquely()
    {
        var service = CreateService();

        var t1 = service.GenerateRandomToken();
        var t2 = service.GenerateRandomToken();

        t1.Should().NotBeNullOrWhiteSpace();
        t1.Should().NotBe(t2);

        var h1 = service.Hash(t1);
        var h2 = service.Hash(t1);

        h1.Should().Be(h2);
        h1.Should().HaveLength(64);
        h1.Should().MatchRegex("^[0-9a-f]{64}$");
    }
}
