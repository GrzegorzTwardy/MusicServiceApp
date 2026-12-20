namespace MusicServiceApi.Services;

public record TokenResult(
    string AccessToken,
    string RawRefreshToken,
    DateTime RefreshTokenExpiryDate
);
