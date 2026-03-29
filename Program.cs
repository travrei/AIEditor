namespace AIEditor;

public class Program
{
    public static async Task Main()
    {
        //Deleta a pasta e a refaz
        if (Directory.Exists("output/parts"))
        {
            Directory.Delete("output/parts", recursive: true);
            Directory.Delete("output");
        }
        Directory.CreateDirectory("output/parts");
        Directory.CreateDirectory("output");

        //Importar o Video
        FfmpegService ffmpegService = new();

        await ffmpegService.ExtractAudioAsync(inputPath: "input/Desenvolvendo um Emulador de Chip8 em Rust!.mp4", outputPath: "output/out.mp3");

        //IA
        VideoAnalyst videoAnalyst = new();

        var segments = await videoAnalyst.GenerateContent(filePath: "output/out.mp3");

        await ffmpegService.CutAndMergeAsync(
            inputPath: "input/Desenvolvendo um Emulador de Chip8 em Rust!.mp4",
            segments: segments,
            outputPath: "output/final.mp4"
        );
    }
}
