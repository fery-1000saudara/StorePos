using MediatR;
using Microsoft.EntityFrameworkCore;
using StorePos.Application.Common.Interfaces;

namespace StorePos.Application.Features.Users.Queries.GetRoles;

public record GetRolesQuery : IRequest<IReadOnlyList<string>>;

public sealed class GetRolesQueryHandler(IAppDbContext db) : IRequestHandler<GetRolesQuery, IReadOnlyList<string>>
{
    public async Task<IReadOnlyList<string>> Handle(GetRolesQuery request, CancellationToken ct)
    {
        return await db.Roles
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .Select(r => r.Name)
            .ToListAsync(ct);
    }
}
