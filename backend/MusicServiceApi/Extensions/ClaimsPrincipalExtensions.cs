using System.Security.Claims;

namespace MusicServiceApi.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal user, out int userId)
    {
        // getting 'sub' claim value (user id)
        // - User - type of ClaimsPricipal, represents user's identity (data collected from received JWT)
        // - ClaimTypes.NameIdentifier is mapped to sub claim
        return int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
    }
}
