using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Domain.Constants;
using StorePos.Domain.Entities;

namespace StorePos.Application.Features.Users.Common;

internal static class RoleResolver
{
    public static async Task<List<Role>> ResolveRolesAsync(
        IAppDbContext db,
        IEnumerable<string> roleNames,
        CancellationToken ct)
    {
        var requested = roleNames
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (requested.Count == 0)
        {
            throw new AppException(400, "At least one valid role is required.");
        }

        var allRoles = await db.Roles.ToListAsync(ct);
        var matched = new List<Role>();
        var unknown = new List<string>();

        foreach (var name in requested)
        {
            var role = allRoles.SingleOrDefault(r => r.Name.ToLowerInvariant() == name);
            if (role is null)
            {
                unknown.Add(name);
            }
            else
            {
                matched.Add(role);
            }
        }

        if (unknown.Count > 0)
        {
            throw new AppException(
                400,
                $"Unknown role(s): {string.Join(", ", unknown)}. Allowed roles: {string.Join(", ", Roles.All)}.");
        }

        return matched;
    }
}
