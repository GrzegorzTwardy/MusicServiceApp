namespace MusicServiceApi.Models;

// pomocniczna metoda do walidacji przesłanych plików audio
public record AudioMetadata(
    int DurationMs,
    string MimeType
);