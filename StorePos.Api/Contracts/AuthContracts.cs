namespace StorePos.Api.Contracts;

public record LoginRequest(string UsernameOrEmail, string Password);

public record RefreshRequest(string RefreshToken);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
