using System.ComponentModel.DataAnnotations;

namespace MusicServiceApi.Dtos.TrackDtos;

public record UpdateTrackAudioDto(
    [Required]
    string ContentType
);
