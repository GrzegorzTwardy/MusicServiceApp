using MusicServiceApi.Enums;

namespace MusicServiceApi.Models;

// rola Guest => brak rekodu w bazie danych

public class User
{
    public int Id { get; init; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Standard;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime? DeletedAt { get; set; } = null;
    public ICollection<Track> Tracks { get; set; } = new List<Track>(); // nav praoprety
}
