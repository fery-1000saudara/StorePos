using StorePos.Application.Common.Models;

namespace StorePos.Application.Features.Auth.Common;

public record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserDto User);

public record RegisterResponse(
    string Message,
    UserDto User,
    string? VerificationToken = null);
