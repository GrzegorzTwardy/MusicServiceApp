using System.ComponentModel.DataAnnotations;

namespace MusicServiceApi.Dtos.TrackDtos;

public record UpdateTrackDto(
    [StringLength(50)] string Title,
    [Range(0, int.MaxValue, ErrorMessage = "Inavlid price.")]
        decimal Price,
    IEnumerable<int> GenreIds,
    int? Bpm,
    bool FileChanged
);
