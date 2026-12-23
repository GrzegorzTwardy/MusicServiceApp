using System.ComponentModel.DataAnnotations.Schema;
using MusicServiceApi.Enums;

namespace MusicServiceApi.Models;

// Properties - udostępniają stan obiektu na zewnątrz klasy, odpowiadają polom (fields)

// Entity Framework Core domyślnie rozpoznaje właściwość Id jako klucz główny 
// i zazwyczaj konfiguruje generowanie wartości po stronie bazy danych.

// EF Core domyślnie korzysta z pustego konstruktora (jesli nie ma żadnego, to automatycznie się generuje)

public class Track
{
    public int Id { get; init; }
    public string Title { get; set; } = string.Empty;
    public int OwnerId { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }
    public int? Bpm { get; set; } // optional
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int? DurationMs { get; set; } // has to be nullable due to 2 part upload
    public string? MimeType { get; set; } // has to be nullable due to 2 part upload
    public TrackStatus Status { get; set; } = TrackStatus.PendingUpload;
    public LicenseType LicenseType { get; set; }
    public SaleStatus SaleStatus { get; set; }
    public int? ReservedByUserId { get; set; }
    public DateTime? ReservationExpiresAt { get; set; }

    public User Owner
    { get; set; } = null!; // nav property 
    public ICollection<Genre> Genres { get; set; } = new List<Genre>();
}

// = string.Empty; jest lepsze od string?, bo druga opcja oznaczałaby, że NULL w bazie jest OK
// .UtcNow jest lepsze od .Now, bo jest uniwersalne, .Now bierze czas lokalny

// 1. public User Owner { get; set; } sprawia, że kompilator daje warning o tym iż Owner może być null (ma type User, czyli byłby to błędne)
// 2. aby usunąć ten warning przypisujemy "null", ale wtedy pojawia się inny warning, że przypisujemy wartość pustą do typu, który nie akceptuje pustych wartości.
// 3. wtedy dodajemy "!" po "null", aby uciszyć warning - dzięki temu nie musimy przypisywać domyślnej wartości, a jednocześnie nasze property nie musi być nullable.