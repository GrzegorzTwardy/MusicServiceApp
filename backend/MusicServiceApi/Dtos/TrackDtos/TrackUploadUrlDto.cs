namespace MusicServiceApi.Dtos.TrackDtos;

public record TrackUploadUrlDto(
    int TrackId,
    string? Url // pre-signed URL or CDN URL
);