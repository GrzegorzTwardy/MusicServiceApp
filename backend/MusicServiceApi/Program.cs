using Microsoft.AspNetCore.Identity;
using MusicServiceApi.Extensions;
using MusicServiceApi.Exceptions;
using MusicServiceApi.Services;
using MusicServiceApi.Workers;
using MusicServiceApi.Models;
using Scalar.AspNetCore;

namespace MusicServiceApi;

public class Program
{
    public static async Task Main(string[] args) // args are arguments provided from CLI when running project; dotnet run [arg1] [arg2]
    {
        // Builder odpowiada za rejestrację zasobów oraz konfigurację aplikacji, zanim zostanie uruchomiona
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddControllers();

        builder.Services.AddRouting(options =>
        {
            options.LowercaseUrls = true; // forcujemy URLy z małych liter, bo ścieżka ciasteczek jest wrażliwa na wielkość liter (mamy api/auth w kodzie)
        });

        builder.Services.AddOpenApi();  // OpenApi - tworzy plik JSON/YAML ze specyfikacją na podstawie analizy enpointów/kontrolerów API z kontenera DI
                                        // Tej specyfikacji użwają narzędzia takie, jak Swagger czy Scalar (i inne narzędzia o różnych przeznaczeniach)

        builder.AddMusicServiceDbContext(); // operacja synchroniczna, która wyłącznie dodaje definicje do kontenera DI.
        builder.AddObjStorage();

        // CORS
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("FrontendPolicy", policy =>
            {
                policy.WithOrigins("https://localhost:5173", "http://localhost:5173") // frontend ports
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });

        // JWT
        builder.AddJwtAuthenticationAndAuthorization();

        // serwisy są scoped, bo kontrolery API i EF Core działają domyślnie w scoped
        builder.Services.AddScoped<ITrackService, TrackService>();
        builder.Services.AddScoped<IStorageService, StorageService>();
        builder.Services.AddScoped<IAudioProcessingService, AudioProcessingService>();
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>(); // PBKDF2 HMACSHA512 for hashing password
        builder.Services.AddScoped<ITokenService, TokenService>();
        builder.Services.AddScoped<IAuthService, AuthService>();
        builder.Services.AddScoped<IUserService, UserService>();

        // hosted services - workery
        builder.Services.AddHostedService<TrackCleanupWorker>();
        builder.Services.AddHostedService<UsersCleanupWorker>();

        // exception handler
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        builder.Services.AddProblemDetails();

        var app = builder.Build();

        app.UseExceptionHandler();
        app.UseStatusCodePages();

        // Wymuszenie InvariantCulture dla całej aplikacji
        // (żeby w DTO wpisywać domyślne 1.00 a nie polskie 1,00)
        var defaultCulture = new System.Globalization.CultureInfo("en-US");
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(defaultCulture),
            SupportedCultures = [defaultCulture],
            SupportedUICultures = [defaultCulture]
        });

        if (app.Environment.IsDevelopment()) // Properties/launchSettings.json określa środowisko uruchomienowe
        {
            app.MapOpenApi(); // udostępnianie endpointa (chyba /openapi/v1) ze specyfikacją JSON/YAML OpenApi
            app.MapScalarApiReference();
        }

        app.UseCors("FrontendPolicy");

        // cookie transport management
        app.UseCookiePolicy(new CookiePolicyOptions
        {
            MinimumSameSitePolicy = SameSiteMode.Strict,
            Secure = app.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest  // HTTP na localhost -> Secure = false; HTTPS -> Secure = true
                : CookieSecurePolicy.Always         // HTTPS -> Secure
        });

        app.UseHttpsRedirection();

        app.UseAuthentication();

        app.UseAuthorization();

        app.MapControllers();

        await app.MigrateDb();

        await app.RunAsync();
    }
}