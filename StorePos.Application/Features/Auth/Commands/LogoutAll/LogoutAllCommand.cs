using MediatR;
using StorePos.Application.Common.Interfaces;
using StorePos.Application.Features.Auth.Common;

namespace StorePos.Application.Features.Auth.Commands.LogoutAll;

public record LogoutAllCommand(Guid UserId) : IRequest;

public sealed class LogoutAllCommandHandler(IAppDbContext db) : IRequestHandler<LogoutAllCommand>
{
    public async Task Handle(LogoutAllCommand request, CancellationToken ct)
    {
        await AuthTokenHelper.RevokeAllActiveRefreshTokensAsync(db, request.UserId, DateTime.UtcNow, ct);
        await db.SaveChangesAsync(ct);
    }
}
