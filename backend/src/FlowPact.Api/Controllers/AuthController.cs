using FlowPact.Api.Security;
using FlowPact.Application.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FlowPact.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AuthenticationService authentication,
    IWebHostEnvironment environment) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<UserSessionView>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authentication.LoginAsync(
            new LoginCommand(request.Username, request.Password),
            cancellationToken);
        Response.Cookies.Append(
            SessionAuthenticationHandler.CookieName,
            result.Token,
            CreateCookieOptions(result.ExpiresAt));
        Response.Headers.CacheControl = "no-store";
        return Ok(result.User);
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var session = User.GetAuthenticatedSession();
        await authentication.LogoutAsync(session.SessionId, cancellationToken);
        Response.Cookies.Delete(
            SessionAuthenticationHandler.CookieName,
            CreateCookieOptions(DateTimeOffset.UnixEpoch));
        Response.Headers.CacheControl = "no-store";
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult Me()
    {
        var session = User.GetAuthenticatedSession();
        Response.Headers.CacheControl = "no-store";
        return Ok(new UserSessionView(
            session.UserId,
            session.Username,
            session.DisplayName,
            session.Role,
            session.Permissions));
    }

    [HttpPut("password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        await authentication.ChangePasswordAsync(
            User.GetAuthenticatedSession(),
            request.CurrentPassword,
            request.NewPassword,
            cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return NoContent();
    }

    private CookieOptions CreateCookieOptions(DateTimeOffset expiresAt)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = environment.IsProduction(),
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = "/",
            Expires = expiresAt
        };
    }

    public sealed record LoginRequest(string Username, string Password);

    public sealed record ChangePasswordRequest(
        string? CurrentPassword,
        string? NewPassword);
}
