namespace MusicServiceApi.Dtos;

public record PagedResultDto<T>(
    IEnumerable<T> Items,
    int TotalItems, // Count of all items from db
    int TotalPages, // Count of pages based on total items and PageSize
    bool HasPreviousPage,
    bool HasNextPage
);