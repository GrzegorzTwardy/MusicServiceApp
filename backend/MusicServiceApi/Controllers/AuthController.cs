using Microsoft.AspNetCore.Mvc;
using MusicServiceApi.Services;
using MusicServiceApi.Extensions;
using MusicServiceApi.Dtos.AuthDtos;
using Microsoft.AspNetCore.Authorization;

namespace MusicServiceApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<UserIdDto>> RegisterUser(RegisterUserDto dto) // int - userId
    {
        var result = await _authService.RegisterAsync(dto);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return Ok(new UserIdDto(result.Data));
    }

    [HttpPost("login")]
    public async Task<ActionResult<AccessTokenDto>> DefaultLogin(LoginUserDto dto)
    {
        var result = await _authService.DefaultLoginAsync(dto);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        Response.AppendRefreshTokenCookie(result.Data!.RawRefreshToken, result.Data.RefreshTokenExpiryDate);

        return Ok(new AccessTokenDto(result.Data.AccessToken));
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<AccessTokenDto>> RefreshTokens()
    {
        if (!Request.Cookies.TryGetValue("refreshToken", out var rawRefreshToken)
            || string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Refresh token is missing.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var result = await _authService.RefreshTokensAsync(rawRefreshToken);

        if (!result.IsSuccess)
        {
            Response.DeleteRefreshTokenCookie();

            return this.FromServiceFailure(result);
        }

        Response.AppendRefreshTokenCookie(result.Data!.RawRefreshToken, result.Data.RefreshTokenExpiryDate);

        return Ok(new AccessTokenDto(result.Data.AccessToken));
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<ActionResult<AccessTokenDto>> ChangePassword(ChangePasswordDto dto)
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var result = await _authService.ChangePasswordAsync(userId, dto);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        Response.AppendRefreshTokenCookie(result.Data!.RawRefreshToken, result.Data.RefreshTokenExpiryDate);

        return Ok(new AccessTokenDto(result.Data.AccessToken));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        if (Request.Cookies.TryGetValue("refreshToken", out var rawRefreshToken)
            && !string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            var result = await _authService.LogoutUserAsync(userId, rawRefreshToken);

            if (!result.IsSuccess)
            {
                Response.DeleteRefreshTokenCookie();
                return this.FromServiceFailure(result);
            }
        }

        Response.DeleteRefreshTokenCookie();
        return NoContent();
    }

    [AllowAnonymous] // user tokens are deleted, so no point in authorizing
    [HttpPost("recover-account")]
    public async Task<ActionResult<AccessTokenDto>> RecoverAccount(LoginUserDto dto)
    {
        var result = await _authService.RecoverUserAsync(dto);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        Response.AppendRefreshTokenCookie(result.Data!.RawRefreshToken, result.Data.RefreshTokenExpiryDate);

        return Ok(new AccessTokenDto(result.Data.AccessToken));
    }

    // [HttpPost("oauth")]
}
