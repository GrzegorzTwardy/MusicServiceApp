using System.ComponentModel.DataAnnotations;

namespace MusicServiceApi.Dtos.UserDtos;

public record DeleteUserAccountDto(
    [Required]
    string CurrentRawPassword
);
