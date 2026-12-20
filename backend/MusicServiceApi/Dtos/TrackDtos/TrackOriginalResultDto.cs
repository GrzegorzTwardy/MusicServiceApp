namespace MusicServiceApi.Dtos.TrackDtos;

public record TrackOriginalResultDto(
    int TrackId,
    string Title,
    string Username,
    decimal Price,
    int? Bpm,
    IEnumerable<string> Genres,
    DateTime UpdatedAt,
    string? MimeType,
    int? DurationMs,
    string PreSignedUrl
);
