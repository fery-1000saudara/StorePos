using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StorePos.Api.Common;
using StorePos.Api.Contracts;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Users.Commands.CreateUser;
using StorePos.Application.Features.Users.Commands.SetUserRoles;
using StorePos.Application.Features.Users.Commands.SetUserStatus;
using StorePos.Application.Features.Users.Commands.UpdateUser;
using StorePos.Application.Features.Users.Queries.GetRoles;
using StorePos.Application.Features.Users.Queries.GetUserById;
using StorePos.Application.Features.Users.Queries.GetUsers;
using StorePos.Domain.Constants;

namespace StorePos.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.Admin)]
public class UsersController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var result = await sender.Send(new GetUsersQuery(page, pageSize, search), ct);
        return Ok(result);
    }

    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetRoles(CancellationToken ct)
    {
        var roles = await sender.Send(new GetRolesQuery(), ct);
        return Ok(roles);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserDto>> GetById(Guid id, CancellationToken ct)
    {
        var user = await sender.Send(new GetUserByIdQuery(id), ct);
        return Ok(user);
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(CreateUserCommand command, CancellationToken ct)
    {
        var user = await sender.Send(command, ct);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserDto>> Update(Guid id, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await sender.Send(new UpdateUserCommand(id, request.FullName, request.Email), ct);
        return Ok(user);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<UserDto>> SetStatus(Guid id, SetStatusRequest request, CancellationToken ct)
    {
        var user = await sender.Send(new SetUserStatusCommand(id, User.GetUserId(), request.IsActive), ct);
        return Ok(user);
    }

    [HttpPut("{id:guid}/roles")]
    public async Task<ActionResult<UserDto>> SetRoles(Guid id, SetRolesRequest request, CancellationToken ct)
    {
        var user = await sender.Send(new SetUserRolesCommand(id, User.GetUserId(), request.Roles), ct);
        return Ok(user);
    }
}
