using System.ComponentModel.DataAnnotations;

namespace MusicServiceApi.Dtos.AuthDtos;

public record ChangePasswordDto(
    [Required]
    string CurrentRawPassword,
    [Required]
    [RegularExpression(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[\W_]).{8,}$",
        ErrorMessage = "Password must be at least 8 characters long and include an uppercase letter, a lowercase letter, a number, and a special character."
    )]
    string NewRawPassword
);
