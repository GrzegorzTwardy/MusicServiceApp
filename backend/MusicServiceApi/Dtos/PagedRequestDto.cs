using System.ComponentModel.DataAnnotations;

namespace MusicServiceApi.Dtos;

public record PagedRequestDto(
    [Range(1, int.MaxValue, ErrorMessage = "Page number must be equal to at least 1.")]
    int PageNumber = 1,
    [Range(1, 100, ErrorMessage = "Page size range from 1 to 100.")]
    int PageSize = 10
);
