using MusicServiceApi.Models;
using FFMpegCore;

namespace MusicServiceApi.Services;

public interface IAudioProcessingService
{
    bool IsContentTypeAllowed(string contentType);
    public string? GetWatermarkPath();
    Task CreateWatermarkedVersionAsync(string inputPath, string outputPath, string watermarkPath, int intervalSeconds);
    Task<AudioMetadata?> GetAudioMetadataAsync(string filePath);
}

public class AudioProcessingService : IAudioProcessingService
{
    private readonly IConfiguration _config;

    private readonly HashSet<string> _allowedAudioContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "audio/mpeg",
        "audio/mp3",
        "audio/wav",
        "audio/x-wav",
        "audio/wave",
        "audio/flac",
        "audio/x-flac",
        "audio/ogg",
        "audio/aac"
    };

    public AudioProcessingService(IConfiguration config)
    {
        _config = config;
    }

    public bool IsContentTypeAllowed(string contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType)) return false;
        return _allowedAudioContentTypes.Contains(contentType);
    }

    public string GetWatermarkPath()
    {
        return _config["AudioProcessing:WatermarkPath"]!;
    }

    public async Task CreateWatermarkedVersionAsync(
        string inputPath,
        string outputPath,
        string watermarkPath,
        int intervalSeconds = 15
    )
    {
        var inputMediaInfo = await FFProbe.AnalyseAsync(inputPath);
        double totalDurationSeconds = inputMediaInfo.Duration.TotalSeconds;
        int loopCount = (int)Math.Ceiling(totalDurationSeconds / intervalSeconds);
        int padMilliseconds = intervalSeconds * 1000;

        // apad: dodaje ciszę na końcu watermarku, aby wyrównać go do pełnych 15 sekund
        // aloop: zapętla watermark określoną liczbę razy
        // amix: łączy oryginalne audio z przygotowaną ścieżką watermarku
        string complexFilter = $"[1:a]apad=pad_len=(44100*{intervalSeconds})[padded];" +
                               $"[padded]aloop=loop={loopCount}:size=44100*{intervalSeconds}[watermark_loop];" +
                               $"[0:a][watermark_loop]amix=inputs=2:duration=first[outa]";

        // 4. Wykonanie operacji przez FFMpegCore
        await FFMpegArguments
            .FromFileInput(inputPath)
            .AddFileInput(watermarkPath)
            .OutputToFile(outputPath, overwrite: true, options => options
                .WithCustomArgument($"-filter_complex \"{complexFilter}\"")
                .WithCustomArgument("-map [outa]")
                .WithCustomArgument($"-t {totalDurationSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}"))
            .ProcessAsynchronously();
    }

    public async Task<AudioMetadata?> GetAudioMetadataAsync(string filePath)
    {
        try
        {
            var mediaAnalysis = await FFProbe.AnalyseAsync(filePath);

            string formatName = mediaAnalysis.Format.FormatName;
            int duration = (int)mediaAnalysis.Duration.TotalMilliseconds;

            return new AudioMetadata(
                MimeType: MapFormatToMimeType(formatName),
                DurationMs: duration
            );
        }
        catch (Exception)
        {
            return null;
        }
    }

    static string MapFormatToMimeType(string formatName)
    {
        // ffprobe returns ',' split formats, ex. "mov,mp4,m4a,3gp..."
        string primaryFormat = formatName.Split(',')[0].ToLower();

        return primaryFormat switch
        {
            "mp3" => "audio/mpeg",
            "m4a" => "audio/mp4",
            "mp4" => "audio/mp4",
            "ogg" => "audio/ogg",
            "oga" => "audio/ogg",
            "flac" => "audio/flac",
            "wav" => "audio/wav",
            "wave" => "audio/wav",
            "matroska" => "audio/webm",
            "webm" => "audio/webm",
            _ => "application/octet-stream"
        };
    }
}
