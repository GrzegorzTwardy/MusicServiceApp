using Microsoft.EntityFrameworkCore;
using MusicServiceApi.Data.Migrations;
using MusicServiceApi.Models;

namespace MusicServiceApi.Data;

public class MusicServiceDbContext : DbContext
{
    public MusicServiceDbContext(DbContextOptions<MusicServiceDbContext> options) : base(options) { }
    // DbContextOptions określa: connection string, dostawcę bazy (tu  MS SQL Server)

    // DbSet<T> - reprezentacja tabeli
    // Set<T>() - metoda zwracająca instancję DbSet<T> (pochodzi z EF Core)
    public DbSet<Track> Tracks => Set<Track>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // REFRESH TOKENS CONFIG
        modelBuilder.Entity<RefreshToken>()
            .Property(rt => rt.TokenHash).HasMaxLength(64); // necessary, makes sure the column type is not nvarchar(max)
                                                            // nvarchar(max) is not suitable for indexes
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasIndex(rt => rt.TokenHash)
                .IsUnique();

            entity.HasOne(rt => rt.User) // 1 user, many refresh tokens
                .WithMany() // rt model doesnt have User property, so navigation is not needed
                .HasForeignKey(rt => rt.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // USERS CONFIG
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Username)
                .IsUnique() // protection against race condition (avoiding duplicates)
                .HasFilter("[DeletedAt] IS NULL");

            entity.HasIndex(u => u.Email)
                .IsUnique() // protection against race condition (avoiding duplicates)
                .HasFilter("[DeletedAt] IS NULL");
        });

        // TRACKS CONFIG
        modelBuilder.Entity<Track>(entity =>
        {
            entity.HasIndex(t => t.Status); // enhaces track cleanup worker performance
        });
    }
}
