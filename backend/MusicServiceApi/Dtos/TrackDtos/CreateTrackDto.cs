using System.ComponentModel.DataAnnotations;

namespace MusicServiceApi.Dtos.TrackDtos;

// property: - makes sure the validation is applied on a property, not on a constructor parameter 
// (since here we're using primary constructor)
public record CreateTrackDto(
    [Required, StringLength(50)] string Title,
    [Required, Range(0, int.MaxValue, ErrorMessage = "Inavlid price.")]
        decimal Price,
    int? Bpm,
    IEnumerable<int> GenreIds, // frontend pobiera dostępne gatunki GET /genres/
    string ContentType // MimeType - frontend is required to provide type for storage's signature
);

// Rekordy w takiej formie:
// -- string Title
// To tak naprawdę:
// -- public string Title { get; init; }