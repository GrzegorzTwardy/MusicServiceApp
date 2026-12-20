using MusicServiceApi.Dtos;
using MusicServiceApi.Dtos.TrackDtos;
using Microsoft.AspNetCore.Mvc;
using MusicServiceApi.Services;
using MusicServiceApi.Extensions;
using Microsoft.AspNetCore.Authorization;

namespace MusicServiceApi.Controllers;

// [FromBody] Dane są pobierane z treści żądania, a nie z adresu URL (np. body w request JSON)

[ApiController]
[Route("api/[controller]")]
public class TracksController : ControllerBase
{
    private readonly ITrackService _trackService;

    public TracksController(ITrackService trackService)
    {
        _trackService = trackService;
    } // constructor injection

    // (Name... nadaje unikalną nazwę dla routingu, dzięki
    // temu w metodzie POST mozna dynamiczne utworzyc URL podając tę nazwę

    [HttpGet] // GET /api/tracks?pageNumber=1&pageSize=10
    public async Task<ActionResult<PagedResultDto<TrackPreviewResultDto>>> GetTracksPage([FromQuery] PagedRequestDto request, CancellationToken cancellationToken) // Nie zwracamy bezpośrednio obiketu, ActionResult obsługuje błędy HTTP
    {
        var result = await _trackService.GetTrackPreviewsPageAsync(request, cancellationToken);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<TrackPreviewResultDto>> GetTrackPreviewById(int id, CancellationToken cancellationToken)
    {
        var result = await _trackService.GetTrackPreviewByIdAsync(id, cancellationToken);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return Ok(result.Data);
    }

    // to pewnie do zmiany jak zaimplementuje serwis platnosci
    // oryginal jest pobierany tylko po zakupieniu
    [Authorize]
    [HttpGet("{id}/download")]
    public async Task<ActionResult<TrackOriginalResultDto>> GetTrackOriginalById(int id, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        // TODO: GetTrackOriginalByIdAsync do modyfikacji, przekazujemy userId i walidujemy zakup użytkownika

        var result = await _trackService.GetTrackOriginalByIdAsync(id, cancellationToken);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return Ok(result.Data);
    }

    // === ADDING NEW TRACK ===
    // 1. register in DB and get pre-signed URL for audio upload
    [Authorize]
    [HttpPost]
    public async Task<ActionResult<TrackUploadUrlDto>> InitiateTrackUpload(CreateTrackDto newTrack, CancellationToken cancellationToken) // tutaj from body wystarczy, nie przesyłamy pliku
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var result = await _trackService.RegisterNewTrackAndGetUploadUrlAsync(userId, newTrack, cancellationToken);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return Ok(result.Data);
    }

    // 2. verify audio file in storage
    [Authorize]
    [HttpPost("{trackId}/complete")]
    public async Task<IActionResult> CompleteTrackUpload(int trackId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var result = await _trackService.CompleteNewTrackUploadAsync(userId, trackId, cancellationToken);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return CreatedAtAction(nameof(GetTrackPreviewById), new { id = result.Data }, null);
    }
    // === ADDING NEW TRACK === END ===

    // === UPDATING TRACK ===
    // 1. update audio file
    [Authorize]
    [HttpPut("{trackId}/upload-url")]
    public async Task<ActionResult<TrackUploadUrlDto>> UpdateTrackAudio(int trackId, [FromBody] UpdateTrackAudioDto dto, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var result = await _trackService.GetUploadUrlForUpdateAsync(userId, trackId, dto.ContentType, cancellationToken);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return Ok(result.Data);
    }

    // upload db and rest if needed
    [Authorize]
    [HttpPut("{trackId}")]
    public async Task<IActionResult> UpdateTrack(int trackId, [FromBody] UpdateTrackDto dto, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var result = await _trackService.CompleteTrackUpdateAsync(userId, trackId, dto, cancellationToken);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return NoContent();
    }

    // === UPDATING TRACK === END ===
    [Authorize]
    [HttpDelete("{trackId}")]
    public async Task<IActionResult> DeleteTrack(int trackId, CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out int userId))
        {
            return Problem(
                title: "Unauthorized",
                detail: "Invalid user ID.",
                statusCode: StatusCodes.Status401Unauthorized
            );
        }

        var result = await _trackService.DeleteTrackAsync(userId, trackId, cancellationToken);

        if (!result.IsSuccess)
        {
            return this.FromServiceFailure(result);
        }

        return NoContent();
    }
}