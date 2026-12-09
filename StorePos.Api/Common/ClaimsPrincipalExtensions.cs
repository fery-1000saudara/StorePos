using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using StorePos.Application.Common.Exceptions;

namespace StorePos.Api.Common;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(raw, out var userId))
        {
            throw new AppException(StatusCodes.Status401Unauthorized, "Invalid authentication token.");
        }

        return userId;
    }
}
