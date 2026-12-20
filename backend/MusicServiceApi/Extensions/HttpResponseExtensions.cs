namespace MusicServiceApi.Extensions;

public static class HttpResponseExtensions
{
    private const string RefreshTokenCookieName = "refreshToken";
    private const string AuthCookiePath = "/api/auth";

    public static void AppendRefreshTokenCookie(this HttpResponse response, string token, DateTime expiresAt)
    {
        response.Cookies.Append(RefreshTokenCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Path = AuthCookiePath,
            Expires = expiresAt
        });
    }

    public static void DeleteRefreshTokenCookie(this HttpResponse response)
    {
        response.Cookies.Delete(RefreshTokenCookieName, new CookieOptions
        {
            Path = AuthCookiePath,
        });
    }
    // TODO: UZYC TYCH METOD W KONTROLERACH:
    // AuthController:
    // - login, refresh, change password, recover account (DODAWANIE)
    // - logout (USUWANIE, endpoint do zrobienia)
    // UsersController:
    // - usuniecie profilu (USUSWANIE)
}
