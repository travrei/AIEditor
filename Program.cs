using System.Text.Json;

namespace AIEditor;

public class Program
{
    public static async Task Main()
    {
        const string outputDirectory = "output";
        var inputPath = Environment.GetEnvironmentVariable("INPUT_VIDEO_PATH")
            ?? "input/Desenvolvendo um Emulador de Chip8 em Rust!.mp4";
        var transcriptionOnly = string.Equals(
            Environment.GetEnvironmentVariable("TRANSCRIBE_ONLY"),
            "true",
            StringComparison.OrdinalIgnoreCase);
        var reuseTranscription = string.Equals(
            Environment.GetEnvironmentVariable("REUSE_TRANSCRIPTION"),
            "true",
            StringComparison.OrdinalIgnoreCase);

        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("Vídeo de entrada não encontrado.", inputPath);
        }

        if (!reuseTranscription && Directory.Exists(outputDirectory))
        {
            Directory.Delete(outputDirectory, recursive: true);
        }

        Directory.CreateDirectory("output/parts");

        FfmpegService ffmpegService = new();
        var audioPath = Path.Combine(outputDirectory, "out.mp3");
        WhisperService whisperService = new();
        var transcriptPath = Path.Combine(outputDirectory, "transcript", "out.json");
        IReadOnlyList<SpeechSegment> speechSegments;

        if (reuseTranscription)
        {
            speechSegments = await whisperService.ReadTranscriptAsync(transcriptPath);
        }
        else
        {
            await ffmpegService.ExtractAudioAsync(inputPath, audioPath);
            speechSegments = await whisperService.TranscribeAsync(audioPath, outputDirectory);
        }

        if (transcriptionOnly)
        {
            Console.WriteLine($"[TRANSCRIPTION COMPLETE: {speechSegments.Count} SPEECH SEGMENTS]");
            return;
        }

        OpenAiVideoAnalyst videoAnalyst = new();
        var segments = await videoAnalyst.SelectHighlightsAsync(speechSegments);
        await File.WriteAllTextAsync(
            Path.Combine(outputDirectory, "selection.json"),
            JsonSerializer.Serialize(segments, new JsonSerializerOptions { WriteIndented = true }));

        await ffmpegService.CutAndMergeAsync(
            inputPath,
            segments: segments,
            outputPath: Path.Combine(outputDirectory, "final.mp4")
        );
    }
}
