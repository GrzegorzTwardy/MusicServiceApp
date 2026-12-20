using Microsoft.EntityFrameworkCore;
using MusicServiceApi.Dtos;
using MusicServiceApi.Dtos.TrackDtos;
using MusicServiceApi.Data;
using MusicServiceApi.Models;
using MusicServiceApi.Enums;
using MusicServiceApi.Exceptions;

namespace MusicServiceApi.Services;

public interface ITrackService
{
    // IEnumerable - nie obsluguje indeksów, nie ma funkcji count, legth
    // Posiada tylko jedną metodę: GetEnumerator(), która zwraca obiekt IEnumerator
    // IEnumerator reporezentuje stan przechodzenia przez IEnumerable i ma swoje właściwości
    Task<ServiceResult<PagedResultDto<TrackPreviewResultDto>>> GetTrackPreviewsPageAsync(PagedRequestDto request, CancellationToken cancellationToken);
    Task<ServiceResult<TrackPreviewResultDto>> GetTrackPreviewByIdAsync(int id, CancellationToken cancellationToken); // GET TRACK metadata with URL to public audio (previews)
    Task<ServiceResult<TrackOriginalResultDto>> GetTrackOriginalByIdAsync(int id, CancellationToken cancellationToken); // GET TRACK metadata with URL to private audio (purchase/download)
    // === UPDATING ===
    Task<ServiceResult<TrackUploadUrlDto>> GetUploadUrlForUpdateAsync(int userId, int trackId, string ContentType, CancellationToken cancellationToken); // FOR OPTIONAL AUDIO UPDATE
    Task<ServiceResult> CompleteTrackUpdateAsync(int userId, int trackId, UpdateTrackDto dto, CancellationToken cancellationToken); // FINISH UPDATE
    // === ADDING === 
    Task<ServiceResult<TrackUploadUrlDto>> RegisterNewTrackAndGetUploadUrlAsync(int userId, CreateTrackDto newTrack, CancellationToken cancellationToken); // INITIATE TRACK ADDITION
    Task<ServiceResult<int>> CompleteNewTrackUploadAsync(int userId, int trackId, CancellationToken cancellationToken); // FINISH ADDITION
    // === DELETING ===
    Task<ServiceResult> DeleteTrackAsync(int userId, int trackId, CancellationToken cancellationToken);
}

// === CompleteTrackUpdateAsync and CompleteNewTrackUploadAsync INFO ===
// If an error occurs while calling these methods, they will:
//  - bring back the previous state of the database,
//  - remove the files from storage (aside from -peding file) if necessary
// This way the database and the storage will be ready for a retry of the upload/update, if the previous ones failed.
// EXCEPTION:
// At the end, if the upload/update itself was a success, the temporary (pending) file is deleted
// from storage, as it's no longer needed - if that operation fails, it will not result in the changes mentioned above,
// The track will be marked as uploaded/updated and the pending file will be removed by a cleanup WORKER eventually.
// ======================================================================

public class TrackService : ITrackService
{
    private readonly MusicServiceDbContext _context;
    private readonly IStorageService _storageService;
    private readonly IAudioProcessingService _audioProcessingService;
    private readonly ILogger<TrackService> _logger;

    public TrackService(
        MusicServiceDbContext context,
        IStorageService storageService,
        IAudioProcessingService audioProcessingService,
        ILogger<TrackService> logger
    )
    {
        _context = context;
        _storageService = storageService;
        _audioProcessingService = audioProcessingService;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResultDto<TrackPreviewResultDto>>> GetTrackPreviewsPageAsync(PagedRequestDto request, CancellationToken cancellationToken)
    {
        var tracks = await _context.Tracks
            .AsNoTracking()
            .Where(t => t.Status == TrackStatus.Uploaded || t.Status == TrackStatus.PendingUpdate)
            .OrderBy(t => t.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(t => new TrackPreviewResultDto(
                TrackId: t.Id,
                Title: t.Title,
                Username: t.Owner.Username,
                Price: t.Price,
                Bpm: t.Bpm,
                Genres: t.Genres.Select(g => g.Name).ToList(),
                UpdatedAt: t.UpdatedAt,
                MimeType: t.MimeType,
                DurationMs: t.DurationMs,
                PreviewUrl: ""
            )).ToListAsync(cancellationToken);

        tracks = tracks
            .Select(t => t with
            {
                PreviewUrl = GetTrackPreviewUrl(t.TrackId, t.UpdatedAt)
            })
            .ToList();

        var totalTracksCount = await _context.Tracks
            .Where(t => t.Status == TrackStatus.Uploaded || t.Status == TrackStatus.PendingUpdate)
            .CountAsync(cancellationToken); // TODO: filtry przekazane z klienta, jeśli tracks korzystało z .Where (filtrowania) to tu też trzeba dać.

        var totalPages = (int)Math.Ceiling(totalTracksCount / (double)request.PageSize);

        return ServiceResult<PagedResultDto<TrackPreviewResultDto>>.Success(
            new PagedResultDto<TrackPreviewResultDto>(
                Items: tracks,
                TotalItems: totalTracksCount,
                TotalPages: totalPages,
                HasPreviousPage: request.PageNumber > 1,
                HasNextPage: request.PageNumber < totalPages
            )
        );
    }

    public async Task<ServiceResult<TrackPreviewResultDto>> GetTrackPreviewByIdAsync(int id, CancellationToken cancellationToken)
    {
        var resultDto = await _context.Tracks
            .AsNoTracking()
            .Where(t => t.Id == id && (t.Status == TrackStatus.Uploaded || t.Status == TrackStatus.PendingUpdate))
            .Select(t => new TrackPreviewResultDto(
                TrackId: t.Id,
                Title: t.Title,
                Username: t.Owner.Username,
                Price: t.Price,
                Bpm: t.Bpm,
                Genres: t.Genres.Select(g => g.Name).ToList(),
                UpdatedAt: t.UpdatedAt,
                MimeType: t.MimeType,
                DurationMs: t.DurationMs,
                PreviewUrl: ""
            )).FirstOrDefaultAsync(cancellationToken);

        if (resultDto is null)
        {
            return ServiceResult<TrackPreviewResultDto>.Failure(
                ErrorType.NotFound,
                "Track not found."
            );
        }

        resultDto = resultDto with
        {
            PreviewUrl = GetTrackPreviewUrl(resultDto.TrackId, resultDto.UpdatedAt)
        };

        return ServiceResult<TrackPreviewResultDto>.Success(resultDto);

    }

    public async Task<ServiceResult<TrackOriginalResultDto>> GetTrackOriginalByIdAsync(int id, CancellationToken cancellationToken)
    {
        var resultDto = await _context.Tracks
            .AsNoTracking()
            .Where(t => t.Id == id && (t.Status == TrackStatus.Uploaded || t.Status == TrackStatus.PendingUpdate))
            .Select(track => new TrackOriginalResultDto(
                TrackId: track.Id,
                Title: track.Title,
                Username: track.Owner.Username,
                Price: track.Price,
                Bpm: track.Bpm,
                Genres: track.Genres.Select(g => g.Name).ToList(),
                UpdatedAt: track.UpdatedAt,
                MimeType: track.MimeType,
                DurationMs: track.DurationMs,
                PreSignedUrl: ""
            ))
            .FirstOrDefaultAsync(cancellationToken);

        if (resultDto is null)
        {
            return ServiceResult<TrackOriginalResultDto>.Failure(
                ErrorType.NotFound,
                "Track not found"
            );
        }

        resultDto = resultDto with
        {
            PreSignedUrl = _storageService.GeneratePreSignedRetrievalUrl(
                resultDto.TrackId.ToString(),
                resultDto.MimeType
            )
        };

        return ServiceResult<TrackOriginalResultDto>.Success(resultDto);
    }

    // === HELPER METHODS ===
    private string GetTrackPreviewUrl(int trackId, DateTime updatedAt)
    {
        var url = _storageService.GetPublicDownloadUrl(trackId.ToString());
        var cacheBustingValue = ((DateTimeOffset)updatedAt).ToUnixTimeSeconds().ToString();

        return $"{url}?v={cacheBustingValue}";
    }

    private static string PendingTrackKey(int trackId) => trackId.ToString() + "-pending";
    // END === HELPER METHODS ===

    // === UPDATING TRACK ===
    // - getting pre-signed url for optional audio update
    public async Task<ServiceResult<TrackUploadUrlDto>> GetUploadUrlForUpdateAsync(int userId, int trackId, string contentType, CancellationToken cancellationToken)
    {
        if (!_audioProcessingService.IsContentTypeAllowed(contentType))
        {
            _logger.LogError(
                "Content-Type: {ContentType} is not a valid audio type.",
                contentType
            );

            return ServiceResult<TrackUploadUrlDto>.Failure(
                ErrorType.Validation,
                "Unsupported audio content type."
            );
        }

        var track = await _context.Tracks
            .FirstOrDefaultAsync(t => t.Id == trackId && (t.Status == TrackStatus.Uploaded || t.Status == TrackStatus.PendingUpdate), cancellationToken);

        if (track is null)
        {
            return ServiceResult<TrackUploadUrlDto>.Failure(
                ErrorType.NotFound,
                "Track to update not found."
            );
        }

        if (track.OwnerId != userId)
        {
            return ServiceResult<TrackUploadUrlDto>.Failure(
                ErrorType.Forbidden,
                "You are not authorized to modify this track."
            );
        }

        track.UpdatedAt = DateTime.UtcNow; // so the cleanup worker doesn't reset the record
        track.Status = TrackStatus.PendingUpdate;
        await _context.SaveChangesAsync(cancellationToken);

        var url = _storageService.GeneratePreSignedUploadUrl(PendingTrackKey(trackId), contentType);
        // we dont set track.IsUploaded = false => because we want to keep the previous state before changing data
        return ServiceResult<TrackUploadUrlDto>.Success(
            new TrackUploadUrlDto(trackId, url)
        );
    }

    // - updating the database + validating new audio if the file was changed
    public async Task<ServiceResult> CompleteTrackUpdateAsync(int userId, int trackId, UpdateTrackDto dto, CancellationToken cancellationToken)
    {
        string? newAudioFilePath = null;
        string? watermarkedFilePath = null;

        string tempAudioKey = PendingTrackKey(trackId);    // tracks/123-pending
        string defaultAudioKey = trackId.ToString();       // tracks/123

        try
        {
            var track = await _context.Tracks
                .Include(t => t.Genres)
                .Where(t => t.Id == trackId && t.Status == TrackStatus.PendingUpdate)
                .FirstOrDefaultAsync(cancellationToken);

            if (track is null)
            {
                return ServiceResult.Failure(
                    ErrorType.NotFound,
                    "Track not found."
                );
            }

            if (track.OwnerId != userId)
            {
                return ServiceResult.Failure(
                    ErrorType.Forbidden,
                    "You are not authorized to upload audio for this track."
                );
            }

            var genres = await GetGenresById(dto.GenreIds, _context);

            if (dto.FileChanged)
            {
                // VALIDATING FILE AND UPDATING THE PREVIEW
                // getting watermark
                var watermarkPath = _audioProcessingService.GetWatermarkPath();

                if (watermarkPath is null)
                {
                    _logger.LogError("Watermark resource is unavailable on the server.");

                    return ServiceResult.Failure(
                        ErrorType.Internal,
                        "An unexpected error occurred while completing track update."
                    );
                }

                // downloading client's file from R2
                newAudioFilePath = await _storageService.DownloadToTempFileAsync(
                    tempAudioKey,
                    cancellationToken
                );

                // validating audio
                if (string.IsNullOrEmpty(newAudioFilePath))
                {
                    return ServiceResult.Failure(
                        ErrorType.Conflict,
                        "The audio file has not been uploaded yet."
                    );
                }

                var trackMetadata = await _audioProcessingService.GetAudioMetadataAsync(newAudioFilePath);

                if (trackMetadata is null || trackMetadata.DurationMs <= 0)
                {
                    return ServiceResult.Failure(
                        ErrorType.Validation,
                        "Invalid audio file or missing metadata."
                    );
                }

                // applying watermark
                watermarkedFilePath = Path.Combine(
                    Path.GetTempPath(),
                    $"{Path.GetFileNameWithoutExtension(newAudioFilePath)}-preview.mp3"
                );

                await _audioProcessingService.CreateWatermarkedVersionAsync(
                    newAudioFilePath,
                    watermarkedFilePath,
                    watermarkPath,
                    15
                );

                // replacing audio in private bucket: overriding the default key file with pending file
                await _storageService.CopyPrivateObjectSameBucket(tempAudioKey, defaultAudioKey);

                // uploading preview to public bucket
                using (var watermarkedStream = new FileStream(watermarkedFilePath, FileMode.Open, FileAccess.Read))
                {
                    await _storageService.PutPublicObjectAsync(
                        defaultAudioKey,
                        watermarkedStream,
                        cancellationToken
                    );
                }

                // UPDATING DATABASE - file metadata
                track.MimeType = trackMetadata.MimeType;
                track.DurationMs = trackMetadata.DurationMs;
            }

            // UPDATING DATABASE - track info
            track.Title = dto.Title;
            track.Price = dto.Price;
            track.Bpm = dto.Bpm;
            track.UpdatedAt = DateTime.UtcNow;

            track.Genres.Clear();

            foreach (var genre in genres)
            {
                track.Genres.Add(genre);
            }

            track.Status = TrackStatus.Uploaded;
            await _context.SaveChangesAsync(cancellationToken);

            if (dto.FileChanged)
            {
                // removing pending private file
                // if it fails we still return success, since the upload itself was a success
                // CancellationToken.None will make sure the method is executed either way
                await ExecuteWithoutThrowing(
                    () => _storageService.DeletePrivateObjectAsync(tempAudioKey, CancellationToken.None),
                    $"Failed to delete pending private file: {tempAudioKey}"
                );
            }

            return ServiceResult.Success();
        }
        catch (MissingGenresException e)
        {
            _logger.LogError(e, "{Message}", e.Message);

            return ServiceResult.Failure(
                ErrorType.Validation,
                e.Message
            );
        }
        finally
        {
            // deleting local temp files
            DeleteLocalFileSafely(newAudioFilePath);
            DeleteLocalFileSafely(watermarkedFilePath);
        }
    }
    // END === UPDATING TRACK ===

    // === ADDING NEW TRACK ===
    // 1. registering new track and getting pre-signed url for audio
    public async Task<ServiceResult<TrackUploadUrlDto>> RegisterNewTrackAndGetUploadUrlAsync(int userId, CreateTrackDto newTrack, CancellationToken cancellationToken)
    {
        try
        {
            if (!_audioProcessingService.IsContentTypeAllowed(newTrack.ContentType))
            {
                var contentType = newTrack.ContentType;

                _logger.LogError(
                    "Content-Type: {ContentType} is not a valid audio type.",
                    contentType
                );

                return ServiceResult<TrackUploadUrlDto>.Failure(
                    ErrorType.Validation,
                    "Unsupported audio content type."
                );
            }

            var owner = await _context.Users.FindAsync([userId], cancellationToken);

            if (owner is null)
            {
                _logger.LogError("Authenticated user (ID: {UserId}) was not found in the database.", userId);

                return ServiceResult<TrackUploadUrlDto>.Failure(
                    ErrorType.Internal,
                    "An unexpected error occurred while verifying your account."
                );
            }

            var genres = await GetGenresById(newTrack.GenreIds, _context);
            var trackToAdd = CreateTrackDtoToTrack(userId, newTrack, genres);
            trackToAdd.Owner = owner;

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            _context.Tracks.Add(trackToAdd);
            await _context.SaveChangesAsync(cancellationToken);

            var presignedUrl = _storageService.GeneratePreSignedUploadUrl(PendingTrackKey(trackToAdd.Id), newTrack.ContentType);

            await transaction.CommitAsync(cancellationToken);

            return ServiceResult<TrackUploadUrlDto>.Success(
                new TrackUploadUrlDto(trackToAdd.Id, presignedUrl)
            );
        }
        catch (MissingGenresException e)
        {
            _logger.LogError(e, "{Message}", e.Message);

            return ServiceResult<TrackUploadUrlDto>.Failure(
                ErrorType.Validation,
                e.Message
            );
        }
    }

    // validating new audio + generating preview + udating storage + updating the db record
    public async Task<ServiceResult<int>> CompleteNewTrackUploadAsync(int userId, int trackId, CancellationToken cancellationToken)
    {
        Track? trackToUpload = null;
        string? newAudioFilePath = null;
        string? watermarkedFilePath = null;

        var defaultAudioKey = trackId.ToString();       // tracks/123
        var tempAudioKey = PendingTrackKey(trackId);    // tracks/123-pending

        bool originalCopied = false;
        bool previewUploaded = false;
        bool databaseUpdated = false;

        try
        {
            // getting watermark
            var watermarkPath = _audioProcessingService.GetWatermarkPath();

            if (watermarkPath is null)
            {
                _logger.LogError("Watermark resource is unavailable on the server.");

                return ServiceResult<int>.Failure(
                    ErrorType.Internal,
                    "An unexpected error occurred while completing track upload."
                );
            }

            // getting track's record from db
            trackToUpload = await _context.Tracks
                .Where(t => t.Id == trackId && (t.Status == TrackStatus.PendingUpload || t.Status == TrackStatus.Uploaded))
                .SingleOrDefaultAsync(cancellationToken);

            if (trackToUpload is null)
            {
                return ServiceResult<int>.Failure(
                    ErrorType.NotFound,
                    "Track has not been registered."
                );
            }

            if (trackToUpload.OwnerId != userId)
            {
                return ServiceResult<int>.Failure(
                    ErrorType.Forbidden,
                    "You are not authorized to modify this track."
                );
            }

            // in a scenario when this method was invoked before and the upload was a success,
            // but the client requests the upload again - we just return success
            if (trackToUpload.Status == TrackStatus.Uploaded)
            {
                return ServiceResult<int>.Success(trackId);
            }

            // downloading client's file from R2
            newAudioFilePath = await _storageService.DownloadToTempFileAsync(
                tempAudioKey,
                cancellationToken
            );

            // validating audio
            if (string.IsNullOrEmpty(newAudioFilePath))
            {
                return ServiceResult<int>.Failure(
                    ErrorType.Conflict,
                    "The audio file has not been uploaded yet."
                );
            }

            var trackMetadata = await _audioProcessingService.GetAudioMetadataAsync(newAudioFilePath);

            if (trackMetadata is null || trackMetadata.DurationMs <= 0)
            {
                return ServiceResult<int>.Failure(
                    ErrorType.Validation,
                    "Invalid audio file or missing metadata."
                );
            }

            // applying watermark
            watermarkedFilePath = Path.Combine(
                Path.GetTempPath(),
                $"{Path.GetFileNameWithoutExtension(newAudioFilePath)}-preview.mp3"
            );

            await _audioProcessingService.CreateWatermarkedVersionAsync(
                newAudioFilePath,
                watermarkedFilePath,
                watermarkPath,
                15
            );

            // private bucket: copying pending file to the file with default key
            await _storageService.CopyPrivateObjectSameBucket(tempAudioKey, defaultAudioKey);
            originalCopied = true;

            // uploading preview to public bucket
            using (var watermarkedStream = new FileStream(watermarkedFilePath, FileMode.Open, FileAccess.Read))
            {
                await _storageService.PutPublicObjectAsync(
                    defaultAudioKey,
                    watermarkedStream,
                    cancellationToken
                );
            }
            previewUploaded = true;

            // updating database
            trackToUpload.MimeType = trackMetadata.MimeType;
            trackToUpload.DurationMs = trackMetadata.DurationMs;
            trackToUpload.UpdatedAt = DateTime.UtcNow;
            trackToUpload.Status = TrackStatus.Uploaded;

            await _context.SaveChangesAsync(cancellationToken);
            databaseUpdated = true;

            // removing pending private file
            // if it fails we still return success, since the upload itself was a success
            await ExecuteWithoutThrowing(
                () => _storageService.DeletePrivateObjectAsync(tempAudioKey, CancellationToken.None),
                $"Failed to delete pending private file: {tempAudioKey}"
            );

            return ServiceResult<int>.Success(trackId);
        }
        finally
        {
            // removing uploaded objects from storage if database update has failed
            if (!databaseUpdated)
            {
                if (originalCopied)
                {
                    await ExecuteWithoutThrowing(() =>
                        _storageService.DeletePrivateObjectAsync(defaultAudioKey, CancellationToken.None),
                        $"Compensation failed: could not delete private object {defaultAudioKey}"
                    );
                }

                if (previewUploaded)
                {
                    await ExecuteWithoutThrowing(() =>
                        _storageService.DeletePublicObjectAsync(defaultAudioKey, CancellationToken.None),
                        $"Compensation failed: could not delete public preview {defaultAudioKey}"
                    );
                }
            }

            // deleting local temp files
            DeleteLocalFileSafely(newAudioFilePath);
            DeleteLocalFileSafely(watermarkedFilePath);
        }
    }
    // END === ADDING NEW TRACK ===

    public async Task<ServiceResult> DeleteTrackAsync(int userId, int trackId, CancellationToken cancellationToken)
    {
        var trackToDelete = await _context.Tracks
            .SingleOrDefaultAsync(t => t.Id == trackId, cancellationToken);

        if (trackToDelete is null || trackToDelete.Status == TrackStatus.PendingDelete)
        {
            return ServiceResult.Failure(
                ErrorType.NotFound,
                "Track not found."
            );
        }

        if (trackToDelete.OwnerId != userId)
        {
            return ServiceResult.Failure(
                ErrorType.Forbidden,
                "You are not authorized to delete this track."
            );
        }

        // TODO: when orders implemented - validate if there is no conflict with other related entities
        // for example: if track is ordered by someone, it shouldn't be marked for deletion

        // changing track status for the worker to handle the deletion (eventually)
        trackToDelete.Status = TrackStatus.PendingDelete;
        await _context.SaveChangesAsync(cancellationToken);

        return ServiceResult.Success();
    }

    // HELPER METHODS
    static Track CreateTrackDtoToTrack(int userId, CreateTrackDto dto, List<Genre> genres)
    {
        return new Track
        {
            Title = dto.Title,
            OwnerId = userId, // to do zmiany, Id bedzie z automatu dzieki autoryzacji
            Price = dto.Price,
            Bpm = dto.Bpm,
            UpdatedAt = DateTime.UtcNow,
            Status = TrackStatus.PendingUpload,
            Genres = genres
            // DurationMs, MimeType - will be assigned after retrieving audio file from R2
        };
    }

    static async Task<List<Genre>> GetGenresById(IEnumerable<int> genreIds, MusicServiceDbContext context)
    {
        var distinctIds = genreIds.Distinct().ToArray();

        List<Genre> genres = await context.Genres
            .Where(g => distinctIds.Contains(g.Id))
            .ToListAsync();

        if (genres.Count != distinctIds.Length)
        {
            throw new MissingGenresException(
                "Some of the provided genres were not found in the database."
            );
        }

        return genres;
    }

    private async Task ExecuteWithoutThrowing(Func<Task> operation, string errorMsg)
    {
        try
        {
            await operation();
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "{ErrorMsg}", errorMsg);
        }
    }

    private void DeleteLocalFileSafely(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
            return;

        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete temporary local file: {FilePath}", filePath);
        }
    }
}
