using System.Diagnostics;

namespace AIEditor;

public class FfmpegService
{
    private async Task RunFfmpegAsync(string arguments)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments = $"-y {arguments}",
                RedirectStandardError = true,
                UseShellExecute = false,
            }
        };

        process.ErrorDataReceived += (sender, e) => Console.WriteLine(e.Data);
        process.Start();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new Exception($"FFmpeg falhou com exit code {process.ExitCode}\nArgs: {arguments}");
        }
    }

    public async Task ExtractAudioAsync(string inputPath, string outputPath)
    {
        Console.WriteLine("[CONVERTING VIDEO FILE TO AUDIO FILE....]");

        await RunFfmpegAsync($"-i \"{inputPath}\" -vn -b:a 64k \"{outputPath}\"");
    }

    public async Task CutAndMergeAsync(string inputPath, List<Segment> segments, string outputPath)
    {
        //1. Cortar cada segmento
        List<String> partFiles = [];
        for (int i = 0; i < segments.Count; i++)
        {
            var partPath = $"output/parts/part_{i:D2}.mp4";
            await RunFfmpegAsync($"-i \"{inputPath}\" -ss {segments[i].Start} -to {segments[i].End} -c copy \"{partPath}\"");
            partFiles.Add(partPath);
        }

        //2. Gerar lista de concatenação
        var listPath = "output/lista.txt";
        await File.WriteAllLinesAsync(listPath, partFiles.Select(f => $"file '{Path.GetFullPath(f)}'"));

        //3. Concatenar tudo
        await RunFfmpegAsync($"-f concat -safe 0 -i \"{listPath}\" -c copy \"{outputPath}\"");
    }
}
