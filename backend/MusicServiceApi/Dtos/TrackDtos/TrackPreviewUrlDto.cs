namespace MusicServiceApi.Dtos.TrackDtos;

public record TrackPreviewUrlDto(
    int TrackId,
    string Url // with cache busting
);
