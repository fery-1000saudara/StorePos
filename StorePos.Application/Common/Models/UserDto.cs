using StorePos.Domain.Entities;

namespace StorePos.Application.Common.Models;

public record UserDto(
    Guid Id,
    string Username,
    string Email,
    string FullName,
    bool IsActive,
    bool EmailConfirmed,
    IReadOnlyList<string> Roles,
    DateTime CreatedAt,
    DateTime? LastLoginAt);

public static class UserMappings
{
    public static UserDto ToDto(User user, IReadOnlyList<string>? roles = null)
    {
        var roleList = roles ?? user.UserRoles.Select(ur => ur.Role.Name).Order().ToArray();
        return new UserDto(
            user.Id,
            user.Username,
            user.Email,
            user.FullName,
            user.IsActive,
            user.EmailConfirmed,
            roleList,
            user.CreatedAt,
            user.LastLoginAt);
    }
}
