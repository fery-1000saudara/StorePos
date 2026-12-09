using StorePos.Domain.Entities;

namespace StorePos.Application.Common.Interfaces;

public interface ITokenService
{
    int RefreshTokenDays { get; }
    (string Token, DateTime ExpiresAt) CreateAccessToken(User user, IEnumerable<string> roles);
    string GenerateRandomToken();
    string Hash(string token);
}
