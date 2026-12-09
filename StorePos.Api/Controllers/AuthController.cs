using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StorePos.Api.Common;
using StorePos.Api.Contracts;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Auth.Commands.ChangePassword;
using StorePos.Application.Features.Auth.Commands.ConfirmEmail;
using StorePos.Application.Features.Auth.Commands.ForgotPassword;
using StorePos.Application.Features.Auth.Commands.Login;
using StorePos.Application.Features.Auth.Commands.Logout;
using StorePos.Application.Features.Auth.Commands.LogoutAll;
using StorePos.Application.Features.Auth.Commands.RefreshToken;
using StorePos.Application.Features.Auth.Commands.Register;
using StorePos.Application.Features.Auth.Commands.ResendVerification;
using StorePos.Application.Features.Auth.Commands.ResetPassword;
using StorePos.Application.Features.Auth.Common;
using StorePos.Application.Features.Auth.Queries.GetMe;

namespace StorePos.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(ISender sender) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<RegisterResponse>> Register(RegisterCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return Ok(result);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await sender.Send(new LoginCommand(request.UsernameOrEmail, request.Password, ip), ct);
        return Ok(result);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest request, CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await sender.Send(new RefreshTokenCommand(request.RefreshToken, ip), ct);
        return Ok(result);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(LogoutCommand command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }

    [HttpPost("logout-all")]
    [Authorize]
    public async Task<IActionResult> LogoutAll(CancellationToken ct)
    {
        await sender.Send(new LogoutAllCommand(User.GetUserId()), ct);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        var user = await sender.Send(new GetMeQuery(User.GetUserId()), ct);
        return Ok(user);
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<ActionResult<MessageResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var result = await sender.Send(
            new ChangePasswordCommand(User.GetUserId(), request.CurrentPassword, request.NewPassword),
            ct);
        return Ok(result);
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<MessageResponse>> ForgotPassword(ForgotPasswordCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return Ok(result);
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<MessageResponse>> ResetPassword(ResetPasswordCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return Ok(result);
    }

    [HttpPost("confirm-email")]
    [AllowAnonymous]
    public async Task<ActionResult<MessageResponse>> ConfirmEmail(ConfirmEmailCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return Ok(result);
    }

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<MessageResponse>> ResendVerification(ResendVerificationCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return Ok(result);
    }
}
