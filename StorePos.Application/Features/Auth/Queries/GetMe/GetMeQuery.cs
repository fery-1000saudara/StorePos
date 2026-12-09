using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Exceptions;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Common.Models;

namespace StorePos.Application.Features.Auth.Queries.GetMe;

public record GetMeQuery(Guid UserId) : IRequest<UserDto>;

public sealed class GetMeQueryHandler(IAppDbContext db) : IRequestHandler<GetMeQuery, UserDto>
{
    public async Task<UserDto> Handle(GetMeQuery request, CancellationToken ct)
    {
        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .SingleOrDefaultAsync(u => u.Id == request.UserId, ct);

        if (user is null)
        {
            throw new AppException(404, "User not found.");
        }

        return UserMappings.ToDto(user);
    }
}
