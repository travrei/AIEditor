using System.Diagnostics;
using System.Text.Json;

namespace AIEditor;

public sealed class WhisperService
{
    public async Task<IReadOnlyList<SpeechSegment>> TranscribeAsync(string audioPath, string outputDirectory)
    {
        var whisperCommand = Environment.GetEnvironmentVariable("WHISPER_CPP_COMMAND")
            ?? Path.Combine(".tools", "whisper.cpp", "build", "bin", "whisper-cli");
        var whisperModel = Environment.GetEnvironmentVariable("WHISPER_CPP_MODEL_PATH")
            ?? Path.Combine(".tools", "whisper-models", "ggml-large-v3-turbo.bin");
        var vadModel = Environment.GetEnvironmentVariable("WHISPER_VAD_MODEL_PATH")
            ?? Path.Combine(".tools", "whisper-models", "ggml-silero-v6.2.0.bin");
        var whisperLanguage = Environment.GetEnvironmentVariable("WHISPER_LANGUAGE") ?? "auto";
        var gpuDevice = Environment.GetEnvironmentVariable("WHISPER_GPU_DEVICE") ?? "0";
        var threads = Environment.GetEnvironmentVariable("WHISPER_THREADS") ?? "4";
        var transcriptDirectory = Path.Combine(outputDirectory, "transcript");
        var transcriptPathWithoutExtension = Path.Combine(transcriptDirectory, Path.GetFileNameWithoutExtension(audioPath));
        var transcriptPath = $"{transcriptPathWithoutExtension}.json";

        Directory.CreateDirectory(transcriptDirectory);
        EnsureFileExists(whisperModel, "modelo do whisper.cpp");
        EnsureFileExists(vadModel, "modelo VAD");

        var arguments = $"-m \"{whisperModel}\" -vm \"{vadModel}\" --vad -l \"{whisperLanguage}\" " +
                        $"-t {threads} -dev {gpuDevice} -oj -of \"{transcriptPathWithoutExtension}\" -f \"{audioPath}\" -np";

        Console.WriteLine("[TRANSCRIBING WITH WHISPER.CPP + VULKAN...]");
        await RunProcessAsync(whisperCommand, arguments);

        if (!File.Exists(transcriptPath))
        {
            throw new FileNotFoundException("O whisper.cpp terminou sem gerar o JSON da transcrição.", transcriptPath);
        }

        return await ReadTranscriptAsync(transcriptPath);
    }

    public async Task<IReadOnlyList<SpeechSegment>> ReadTranscriptAsync(string transcriptPath)
    {
        if (!File.Exists(transcriptPath))
        {
            throw new FileNotFoundException("Não foi encontrado o JSON da transcrição.", transcriptPath);
        }

        await using var stream = File.OpenRead(transcriptPath);
        var transcript = await JsonSerializer.DeserializeAsync<WhisperCppTranscript>(stream, JsonOptions)
            ?? throw new InvalidDataException("Não foi possível ler o JSON gerado pelo whisper.cpp.");

        var segments = transcript.Transcription?
            .Where(segment => segment.Offsets is not null && segment.Offsets.To > segment.Offsets.From && !string.IsNullOrWhiteSpace(segment.Text))
            .Select(segment => new SpeechSegment
            {
                Start = TimeSpan.FromMilliseconds(segment.Offsets!.From),
                End = TimeSpan.FromMilliseconds(segment.Offsets!.To),
                Text = segment.Text.Trim()
            })
            .ToList() ?? [];

        if (segments.Count == 0)
        {
            throw new InvalidDataException("O whisper.cpp não encontrou segmentos de fala na transcrição.");
        }

        return segments;
    }

    private static async Task RunProcessAsync(string fileName, string arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false
            }
        };

        try
        {
            process.Start();
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            throw new InvalidOperationException(
                $"Não foi possível iniciar '{fileName}'. Compile o whisper.cpp com Vulkan ou defina WHISPER_CPP_COMMAND.",
                exception);
        }

        process.ErrorDataReceived += (_, eventArgs) => Console.WriteLine(eventArgs.Data);
        process.OutputDataReceived += (_, _) => { };
        process.BeginErrorReadLine();
        process.BeginOutputReadLine();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"O whisper.cpp falhou com exit code {process.ExitCode}.");
        }
    }

    private static void EnsureFileExists(string path, string description)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Não foi encontrado o {description}.", path);
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed class WhisperCppTranscript
    {
        public List<WhisperCppSegment>? Transcription { get; init; }
    }

    private sealed class WhisperCppSegment
    {
        public string Text { get; init; } = "";
        public WhisperOffsets? Offsets { get; init; }
    }

    private sealed class WhisperOffsets
    {
        public long From { get; init; }
        public long To { get; init; }
    }
}
