namespace AIEditor;

using Google.GenAI;
using Google.GenAI.Types;
using System.Text.Json;

public class Segment
{
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
}

public class VideoAnalyst
{
    public async Task<List<Segment>> GenerateContent(string filePath)
    {
        Client client = new();

        File? uploadResponse = null;

        Console.WriteLine("[UPLOADING THE AUDIO....]");
        try
        {
            uploadResponse = await client.Files.UploadAsync(filePath);
            Console.WriteLine("UPLOAD OK!");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"---ERRO:{ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }

        var contents = new List<Content> {
                new() {
                    Role = "user",
                    Parts =
                    [
                        new Part { FileData = new FileData { FileUri = uploadResponse?.Uri, MimeType = "audio/mp3" } },
                        new Part { Text = @"Você é um editor de vídeo para um canal de YouTube de programação.
                        Essa é uma live de Twitch de coding, onde o streamer está desenvolvendo um emulador de Chip-8 em Rust.

                        Objetivo: selecionar os melhores momentos para um vídeo de YouTube de 10-15 minutos.

                        Critérios para MANTER:
                        - Explicações de conceitos técnicos
                        - Momento em que um bug é descoberto e resolvido
                        - Quando algo finalmente funciona
                        - Decisões de design interessantes
                        - Reações a erros inesperados

                        Critérios para CORTAR:
                        - Digitação silenciosa sem narração
                        - Pesquisa sem comentário
                        - Compilação rodando sem fala
                        - Silêncio ou hesitações longas

                        Responda SOMENTE com um array JSON, sem texto adicional, sem markdown:
                        [{""start"": ""MM:SS"", ""end"": ""MM:SS"", ""reason"": ""-""}]"  }
                    ]
                }
            };

        Console.WriteLine("[TRANSCRIPTING...]");
        var response = await client.Models.GenerateContentAsync(
            model: "gemini-3-flash-preview", contents
        );

        var json = response.Candidates?[0].Content?.Parts?[0].Text ?? "[]";
        var segments = JsonSerializer.Deserialize<List<Segment>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return segments ?? [];
    }
}
