namespace MusicServiceApi.Enums;

public enum ErrorType
{
    BadRequest, // 400 - Złe zapytanie / błąd składni
    Unauthorized, // 401
    Forbidden, // 403 Forbidden
    NotFound,   // 404 - Zasób nie istnieje
    Conflict,   // 409 - Konflikt stanu (np. unikalność danych)
    Validation, // 422 - Błąd walidacji biznesowej / pól
    Internal    // 500 - Nieoczekiwany błąd serwera
}