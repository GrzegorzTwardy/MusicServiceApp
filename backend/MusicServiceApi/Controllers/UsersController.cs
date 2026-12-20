using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MusicServiceApi.Extensions;
using MusicServiceApi.Services;
using MusicServiceApi.Dtos.UserDtos;

namespace MusicServiceApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [Authorize]
    [HttpDelete("me")]
    public async Task<IActionResult> DeleteMyAccount(DeleteUserAccountDto dto)
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var result = await _userService.MarkUserAsDeletedAsync(userId, dto.CurrentRawPassword);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        Response.DeleteRefreshTokenCookie();

        return NoContent();
    }
}
