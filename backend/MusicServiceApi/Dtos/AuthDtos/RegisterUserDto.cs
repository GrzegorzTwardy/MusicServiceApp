using System.ComponentModel.DataAnnotations;

namespace MusicServiceApi.Dtos.AuthDtos;

public record RegisterUserDto(
    [Required]
    [Length(3, 32, ErrorMessage = "Username must be between 3 and 32 characters long")]
    string Username,
    [
        Required,
        EmailAddress
    ]
    string Email,
    [Required]
    [RegularExpression(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[\W_]).{8,}$",
        ErrorMessage = "Password must be at least 8 characters long and include an uppercase letter, a lowercase letter, a number, and a special character."
    )]
    string Password
);
