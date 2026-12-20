using System.ComponentModel.DataAnnotations;

namespace MusicServiceApi.Dtos.AuthDtos;

public record LoginUserDto(
    [Required]
    string Identifier, // username / email
    [Required]
    string Password
);
