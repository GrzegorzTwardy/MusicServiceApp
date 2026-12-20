namespace MusicServiceApi.Dtos.TrackDtos;

public record TrackPreviewResultDto(
    int TrackId,
    string Title,
    string Username,
    decimal Price,
    int? Bpm,
    IEnumerable<string> Genres,
    DateTime UpdatedAt,
    string? MimeType,
    int? DurationMs,
    string PreviewUrl // CDN address
);
