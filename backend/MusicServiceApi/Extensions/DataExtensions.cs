using MusicServiceApi.Models;
using MusicServiceApi.Enums;
using MusicServiceApi.Data;
using Microsoft.EntityFrameworkCore;
using Amazon.S3;
using Amazon.Runtime;


namespace MusicServiceApi.Extensions;

public static class DataExtensions
{
    public static void AddMusicServiceDbContext(this WebApplicationBuilder builder)
    {
        string? connectionString = builder.Configuration.GetConnectionString("MusicService");

        builder.Services.AddSqlServer<MusicServiceDbContext>(
            connectionString,
            optionsAction: options => options
            .UseSeeding((context, _) =>
            {
                SeedDb(context);
            })
            .UseAsyncSeeding(async (context, _, cancellationToken) =>
            {
                await SeedDbAsync(context, cancellationToken);
            })
        );
    }

    public static async Task MigrateDb(this WebApplication app)
    {
        using var scope = app.Services.CreateScope(); // dzieki using scope jest zwolniony po skonczeniu dzialania
        var context = scope.ServiceProvider.GetRequiredService<MusicServiceDbContext>();

        await context.Database.MigrateAsync();

        // Po co scope (zakres):
        // Serwisy mogą być rejestrowane jako transient, scoped lub signleton
        // - są to OKRESY ISTNIENIA (lifetimes).
        // Scope (zakres) to tymczasowe środowisko, w którym możemy korzystać z instnacji
        // serwisów zarejetrowanych jako scoped lub transient.

        // W przypadku TrackService (serwis dla konktrolera API) nie musimy ręcznie tworzyć
        // scope. Robi to za nas Scoped Service Provider, który dla każego requesta HTTP
        // tworzy nowy scope.

        // Natomiast tutaj już musimy utworzyć scope, bo chcemy w konkretnym miejscu skorzystać z
        // usługi (w tym wypadku DbContext jako scoped).

        // app.Serivce - main/root provider, dostawca usług zarejestrowanych jako singleton
        //      (chociaż teoretycznie da się też transient)
        // IServiceScope - zakres, z którego można pobierać usługi Scoped i Transient
    }

    public static void AddObjStorage(this WebApplicationBuilder builder)
    {
        // var accountId = builder.Configuration["ObjectStorage:AccountId"];
        var accessKeyId = builder.Configuration["ObjectStorage:AccessKeyId"]; // from user sercrets
        var secretAccessKey = builder.Configuration["ObjectStorage:SecretAccessKey"]; // from user sercrets
        var bucketName = builder.Configuration["ObjectStorage:BucketName"];
        var serviceUrl = builder.Configuration["ObjectStorage:ServiceURL"]; // contains account id

        var creds = new BasicAWSCredentials(accessKeyId, secretAccessKey);

        builder.Services.AddSingleton<IAmazonS3>(_ =>
            new AmazonS3Client(
                creds,
                new AmazonS3Config
                {
                    ServiceURL = serviceUrl,
                    AuthenticationRegion = "auto",
                    ForcePathStyle = true,
                    RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                    ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
                }
            ));
    }

    private static void SeedDb(DbContext context)
    {
        // tutaj context jest DbContext, a nie MusicServiceDbContext, dlatego nie podajemy nazw encji
        // Users
        User user1, user2, user3;
        if (!context.Set<User>().Any())
        {
            user1 = new User
            {
                Username = "User1",
                Email = "user1@email.com",
                Role = UserRole.Standard,
                PasswordHash = "AQAAAAIAAYagAAAAEG5dIZQsW/+anjIe4DhlAc1W9MR0o5c3gtfk1uVjYlsfq4IhM99jEBOkNxoROFXBDA=="
                // password1
            };
            user2 = new User
            {
                Username = "User2",
                Email = "user2@email.com",
                Role = UserRole.Standard,
                PasswordHash = "AQAAAAIAAYagAAAAEJLbnq2dOVrAeasMs5Z8XuP+AJRfcnBGFMIpbodDF9E0SYJAG/8ddWrj19UjJ4lOVA=="
                // password2
            };
            user3 = new User
            {
                Username = "User3",
                Email = "user3@email.com",
                Role = UserRole.Admin,
                PasswordHash = "AQAAAAIAAYagAAAAEO2Ex7eVMvzyD+4LSdJZUYySKAZfPahXxAqi/ecGzEjjEF5hh3DNaWC3DRI2eA6cCg=="
                // password3
            };

            context.Set<User>().AddRange(user1, user2, user3);
        }
        else
        {
            var users = context.Set<User>().ToList();
            user1 = users.Single(u => u.Username == "User1");
            user2 = users.Single(u => u.Username == "User2");
            user3 = users.Single(u => u.Username == "User3");
        }

        // Genres
        Genre rap, trap, house, techno, experimental;

        if (!context.Set<Genre>().Any())
        {
            rap = new Genre { Name = "Rap" };
            trap = new Genre { Name = "Trap" };
            house = new Genre { Name = "House" };
            techno = new Genre { Name = "Techno" };
            experimental = new Genre { Name = "Experimental" };

            context.Set<Genre>().AddRange(rap, trap, house, techno, experimental);
        }
        else
        {
            var genres = context.Set<Genre>().ToList();
            rap = genres.Single(g => g.Name == "Rap");
            trap = genres.Single(g => g.Name == "Trap");
            house = genres.Single(g => g.Name == "House");
            techno = genres.Single(g => g.Name == "Techno");
            experimental = genres.Single(g => g.Name == "Experimental");
        }

        // Tracks
        if (!context.Set<Track>().Any())
        {
            context.Set<Track>().AddRange(
                new Track
                {
                    Title = "Track 1",
                    Owner = user1,
                    Price = 20.99m,
                    Bpm = 128,
                    UpdatedAt = DateTime.UtcNow,
                    DurationMs = 200000,
                    MimeType = "audio/wav",
                    Genres = new List<Genre> { rap },
                    Status = TrackStatus.Uploaded
                },
                new Track
                {
                    Title = "Track 2",
                    Owner = user2,
                    Price = 45.59m,
                    Bpm = 126,
                    UpdatedAt = DateTime.UtcNow.AddDays(-2),
                    DurationMs = 270000,
                    MimeType = "audio/mpeg",
                    Genres = new List<Genre> { rap, trap },
                    Status = TrackStatus.Uploaded
                },
                new Track
                {
                    Title = "Track 3",
                    Owner = user1,
                    Price = 30m,
                    Bpm = 160,
                    UpdatedAt = DateTime.UtcNow,
                    DurationMs = 140000,
                    MimeType = "audio/flac",
                    Genres = new List<Genre> { house },
                    Status = TrackStatus.Uploaded
                },
                new Track
                {
                    Title = "Track 4",
                    Owner = user3,
                    Price = 60.59m,
                    Bpm = 90,
                    UpdatedAt = DateTime.UtcNow,
                    DurationMs = 300000,
                    MimeType = "audio/wav",
                    Genres = new List<Genre> { techno },
                    Status = TrackStatus.Uploaded
                },
                new Track
                {
                    Title = "Track 5",
                    Owner = user2,
                    Price = 30.99m,
                    Bpm = 120,
                    UpdatedAt = DateTime.UtcNow.AddDays(-1),
                    DurationMs = 260000,
                    MimeType = "audio/flac",
                    Genres = new List<Genre> { rap, experimental },
                    Status = TrackStatus.Uploaded
                }
            );
        }

        context.SaveChanges();
    }

    private static async Task SeedDbAsync(DbContext context, CancellationToken cancellationToken = default)
    {
        // Users
        User user1, user2, user3;
        if (!await context.Set<User>().AnyAsync(cancellationToken))
        {
            user1 = new User
            {
                Username = "User1",
                Email = "user1@email.com",
                Role = UserRole.Standard,
                PasswordHash = "AQAAAAIAAYagAAAAEG5dIZQsW/+anjIe4DhlAc1W9MR0o5c3gtfk1uVjYlsfq4IhM99jEBOkNxoROFXBDA=="
                // password1
            };
            user2 = new User
            {
                Username = "User2",
                Email = "user2@email.com",
                Role = UserRole.Standard,
                PasswordHash = "AQAAAAIAAYagAAAAEJLbnq2dOVrAeasMs5Z8XuP+AJRfcnBGFMIpbodDF9E0SYJAG/8ddWrj19UjJ4lOVA=="
                // password2
            };
            user3 = new User
            {
                Username = "User3",
                Email = "user3@email.com",
                Role = UserRole.Admin,
                PasswordHash = "AQAAAAIAAYagAAAAEO2Ex7eVMvzyD+4LSdJZUYySKAZfPahXxAqi/ecGzEjjEF5hh3DNaWC3DRI2eA6cCg=="
                // password3
            };

            await context.Set<User>().AddRangeAsync(new[] { user1, user2, user3 }, cancellationToken);
        }
        else
        {
            var users = await context.Set<User>().ToListAsync(cancellationToken);
            user1 = users.Single(u => u.Username == "User1");
            user2 = users.Single(u => u.Username == "User2");
            user3 = users.Single(u => u.Username == "User3");
        }

        // Genres
        Genre rap, trap, house, techno, experimental;

        if (!await context.Set<Genre>().AnyAsync(cancellationToken))
        {
            rap = new Genre { Name = "Rap" };
            trap = new Genre { Name = "Trap" };
            house = new Genre { Name = "House" };
            techno = new Genre { Name = "Techno" };
            experimental = new Genre { Name = "Experimental" };

            await context.Set<Genre>().AddRangeAsync(new[] { rap, trap, house, techno, experimental }, cancellationToken);
        }
        else
        {
            var genres = await context.Set<Genre>().ToListAsync(cancellationToken);
            rap = genres.Single(g => g.Name == "Rap");
            trap = genres.Single(g => g.Name == "Trap");
            house = genres.Single(g => g.Name == "House");
            techno = genres.Single(g => g.Name == "Techno");
            experimental = genres.Single(g => g.Name == "Experimental");
        }

        // Tracks
        if (!await context.Set<Track>().AnyAsync(cancellationToken))
        {
            var tracks = new[]
            {
            new Track
            {
                Title = "Track 1",
                Owner = user1,
                Price = 20.99m,
                Bpm = 128,
                UpdatedAt = DateTime.UtcNow,
                DurationMs = 200000,
                MimeType = "audio/wav",
                Genres = new List<Genre> { rap },
                Status = TrackStatus.Uploaded
            },
            new Track
            {
                Title = "Track 2",
                Owner = user2,
                Price = 45.59m,
                Bpm = 126,
                UpdatedAt = DateTime.UtcNow.AddDays(-2),
                DurationMs = 270000,
                MimeType = "audio/mpeg",
                Genres = new List<Genre> { rap, trap },
                Status = TrackStatus.Uploaded
            },
            new Track
            {
                Title = "Track 3",
                Owner = user1,
                Price = 30m,
                Bpm = 160,
                UpdatedAt = DateTime.UtcNow,
                DurationMs = 140000,
                MimeType = "audio/flac",
                Genres = new List<Genre> { house },
                Status = TrackStatus.Uploaded
            },
            new Track
            {
                Title = "Track 4",
                Owner = user3,
                Price = 60.59m,
                Bpm = 90,
                UpdatedAt = DateTime.UtcNow,
                DurationMs = 300000,
                MimeType = "audio/wav",
                Genres = new List<Genre> { techno },
                Status = TrackStatus.Uploaded
            },
            new Track
            {
                Title = "Track 5",
                Owner = user2,
                Price = 30.99m,
                Bpm = 120,
                UpdatedAt = DateTime.UtcNow.AddDays(-1),
                DurationMs = 260000,
                MimeType = "audio/flac",
                Genres = new List<Genre> { rap, experimental },
                Status = TrackStatus.Uploaded
            }
        };

            await context.Set<Track>().AddRangeAsync(tracks, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}