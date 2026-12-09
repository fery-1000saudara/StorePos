namespace StorePos.Domain.Entities;

public enum UserTokenType
{
    EmailVerification,
    PasswordReset
}

public class UserToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string TokenHash { get; set; } = string.Empty;
    public UserTokenType Type { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UsedAt { get; set; }
}
