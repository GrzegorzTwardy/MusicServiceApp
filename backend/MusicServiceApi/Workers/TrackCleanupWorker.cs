using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MusicServiceApi.Data;
using MusicServiceApi.Enums;
using MusicServiceApi.Models;
using MusicServiceApi.Services;

namespace MusicServiceApi.Workers;

public class TrackCleanupWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TrackCleanupWorker> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromHours(1); // how often the tracks are checked
    private readonly TimeSpan _uploadExpirationTime = TimeSpan.FromHours(24); // how long can pending tracks last

    public TrackCleanupWorker(IServiceProvider serviceProvider, ILogger<TrackCleanupWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("(Track Cleanup Worker) Cleaning up unuploaded tracks and tracks to delete...");

        using var timer = new PeriodicTimer(_checkInterval);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await CleanupPendingDeletionsAsync(stoppingToken);
                await CleanupAbandonedUploadsAsync(stoppingToken);
                await CleanupAbandonedUpdatesAsync(stoppingToken);

                await timer.WaitForNextTickAsync(stoppingToken); // suspends next iteration for the next tick
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("(Track Cleanup Worker) Operation cancelled.");
        }
    }

    private Task CleanupAbandonedUploadsAsync(CancellationToken cancellationToken)
    {
        var cutoffDate = DateTime.UtcNow.Subtract(_uploadExpirationTime);

        return ProcessCleanupBatchAsync(
            operationName: "pending uploads",
            predicate: t => t.Status == TrackStatus.PendingUpload && t.UpdatedAt <= cutoffDate,
            cleanupAction: async (track, context, storage, ct) =>
            {
                await storage.DeletePrivateObjectAsync($"{track.Id}-pending", ct);
                context.Remove(track);
            },
            cancellationToken
        );
    }

    private Task CleanupAbandonedUpdatesAsync(CancellationToken cancellationToken)
    {
        var cutoffDate = DateTime.UtcNow.Subtract(_uploadExpirationTime);

        return ProcessCleanupBatchAsync(
            operationName: "pending updates",
            predicate: t => t.Status == TrackStatus.PendingUpdate && t.UpdatedAt <= cutoffDate,
            cleanupAction: async (track, _, storage, ct) =>
            {
                await storage.DeletePrivateObjectAsync($"{track.Id}-pending", ct);
                track.Status = TrackStatus.Uploaded;
            },
            cancellationToken
        );
    }

    private Task CleanupPendingDeletionsAsync(CancellationToken cancellationToken)
    {
        return ProcessCleanupBatchAsync(
            operationName: "pending deletions",
            predicate: t => t.Status == TrackStatus.PendingDelete,
            cleanupAction: async (track, context, storage, ct) =>
            {
                var defaultKey = track.Id.ToString();
                await storage.DeletePublicObjectAsync(defaultKey, ct);
                await storage.DeletePrivateObjectAsync(defaultKey, ct);
                await storage.DeletePrivateObjectAsync($"{defaultKey}-pending", ct);
                context.Remove(track);
            },
            cancellationToken
        );
    }

    private async Task ProcessCleanupBatchAsync(
        string operationName,
        Expression<Func<Track, bool>> predicate,
        Func<Track, MusicServiceDbContext, IStorageService, CancellationToken, Task> cleanupAction,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await using var scope = _serviceProvider.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<MusicServiceDbContext>();
            var storageService = scope.ServiceProvider.GetRequiredService<IStorageService>();

            var tracks = await context.Tracks
                .Where(predicate)
                .ToListAsync(cancellationToken);

            if (tracks.Count == 0)
            {
                return;
            }

            _logger.LogInformation("(Track Cleanup Worker) Found {Count} tracks for {Operation}.", tracks.Count, operationName);

            foreach (var track in tracks)
            {
                try
                {
                    await cleanupAction(track, context, storageService, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw; // forcing worker to stop in ExecuteAsync
                }
                catch (Exception e)
                {
                    _logger.LogError(
                        e,
                        "(Track Cleanup Worker) Failed to process {Operation} for TrackId: {TrackId}",
                        operationName,
                        track.Id
                    );
                }
            }

            await context.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // forcing worker to stop in ExecuteAsync
        }
        catch (Exception e)
        {
            _logger.LogError(e, "(Track Cleanup Worker) An error occurred during {Operation}.", operationName);
        }
    }
}