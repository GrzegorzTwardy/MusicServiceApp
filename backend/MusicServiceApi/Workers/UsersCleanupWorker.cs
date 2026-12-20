using Microsoft.EntityFrameworkCore;
using MusicServiceApi.Data;
using MusicServiceApi.Enums;

namespace MusicServiceApi.Workers;

public sealed class UsersCleanupWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<UsersCleanupWorker> _logger;
    private readonly int _recoveryDays;
    private readonly TimeSpan _interval = TimeSpan.FromHours(24);

    public UsersCleanupWorker(
        ILogger<UsersCleanupWorker> logger,
        IServiceProvider serviceProvider,
        IConfiguration config
    )
    {
        _logger = logger;
        _serviceProvider = serviceProvider;
        _recoveryDays = config.GetValue("AccountRecoveryDays", 30);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("(User Cleanup Worker) Cleaning up users to anonymize...");

        using var timer = new PeriodicTimer(_interval);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await AnonymizeExpiredUserAccountsAsync(stoppingToken);
                await timer.WaitForNextTickAsync(stoppingToken);
            }


        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("(User Cleanup Worker) Operation cancelled.");
        }
    }

    private async Task AnonymizeExpiredUserAccountsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _serviceProvider.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<MusicServiceDbContext>();

            DateTime deadlineDate = DateTime.UtcNow.AddDays(-1 * _recoveryDays);

            var usersToAnonymize = await context.Users
                .Where(u => u.DeletedAt != null
                            && u.DeletedAt <= deadlineDate
                            && u.PasswordHash != string.Empty) // string.Empty, żeby nie przetwarzać zanonimizowanych userów
                .ToListAsync(cancellationToken);

            if (usersToAnonymize.Count == 0)
            {
                return;
            }

            _logger.LogInformation("(User Cleanup Worker) Found {UsersToDeleteCount} users to anonymize.", usersToAnonymize.Count);

            var userIds = usersToAnonymize.Select(u => u.Id).ToList();

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            foreach (var user in usersToAnonymize)
            {
                // updating user data
                user.Username = "Deleted User";
                user.Email = string.Empty;
                user.PasswordHash = string.Empty;
            }

            await context.SaveChangesAsync(cancellationToken);

            // changing users tracks status
            await context.Tracks
                .Where(t => userIds.Contains(t.OwnerId)
                            && (t.Status == TrackStatus.Uploaded
                                || t.Status == TrackStatus.PendingUpload
                                || t.Status == TrackStatus.PendingUpdate))
                .ExecuteUpdateAsync(
                    s => s.SetProperty(t => t.Status, TrackStatus.PendingDelete),
                    cancellationToken
                );

            // deleteing refresh tokens (just in case)
            await context.RefreshTokens
                .Where(rt => userIds.Contains(rt.UserId))
                .ExecuteDeleteAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "(User Cleanup Worker) Successfully anonymized {Count} accounts.",
                usersToAnonymize.Count
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // will log information instead of an error in execute async
        }
        catch (Exception e)
        {
            _logger.LogError(e, "(User Cleanup Worker) An error occurred while cleaning up expired user accounts.");
        }
    }
}