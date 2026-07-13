using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace AIEditor;

public sealed class OpenAiVideoAnalyst
{
    private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromMinutes(5) };
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<List<Segment>> SelectHighlightsAsync(IReadOnlyList<SpeechSegment> speechSegments)
    {
        var baseUrl = RequiredEnvironmentVariable("OPENAI_BASE_URL").TrimEnd('/');
        var model = RequiredEnvironmentVariable("OPENAI_MODEL");
        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

        var messages = new[]
        {
            new { role = "system", content = "Você é um editor de vídeo. Responda exclusivamente com um objeto JSON válido." },
            new { role = "user", content = BuildPrompt(speechSegments) }
        };
        object requestPayload = string.Equals(model, "openrouter/free", StringComparison.OrdinalIgnoreCase)
            ? new
            {
                model,
                temperature = 0.2,
                messages
            }
            : new
            {
                model,
                temperature = 0.2,
                response_format = new { type = "json_object" },
                messages
            };

        var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions")
        {
            Content = JsonContent.Create(requestPayload)
        };

        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        Console.WriteLine("[SELECTING HIGHLIGHTS WITH OPENAI-COMPATIBLE API...]");
        using var response = await HttpClient.SendAsync(request);
        var responseBody = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"A API compatível com OpenAI respondeu {(int)response.StatusCode}: {responseBody}");
        }

        var completion = JsonSerializer.Deserialize<ChatCompletionResponse>(responseBody, JsonOptions);
        var json = completion?.Choices?.FirstOrDefault()?.Message?.Content;
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException($"A API não retornou conteúdo na primeira escolha. Resposta: {responseBody}");
        }

        var highlights = JsonSerializer.Deserialize<HighlightResponse>(ExtractJsonObject(json), JsonOptions)?.Segments;
        if (highlights is null || highlights.Count == 0)
        {
            throw new InvalidDataException("A API não retornou nenhum segmento selecionado.");
        }

        ValidateHighlights(highlights, speechSegments);
        return highlights;
    }

    private static string BuildPrompt(IReadOnlyList<SpeechSegment> speechSegments) => $$"""
        Uma live será condensada em um vídeo de YouTube de 10 a 15 minutos.
        Selecione os momentos mais interessantes: explicações e comentários relevantes,
        reações, interações divertidas e acontecimentos que fazem sentido fora da live.
        Descarte silêncios, hesitações longas, repetição e trechos sem contexto.

        Escolha apenas intervalos contidos nos horários de fala listados abaixo. Combine linhas
        contíguas quando necessário. Some a duração dos intervalos antes de responder: a duração
        total DEVE ficar entre 10:00 e 15:00. Nunca retorne menos de 10 minutos; há material
        suficiente nesta transcrição. Prefira segmentos mais longos e coerentes quando precisar
        atingir a duração mínima.

        Responda exatamente neste formato JSON:
        {"segments":[{"start":"HH:MM:SS","end":"HH:MM:SS","reason":"motivo curto"}]}

        TRANSCRIÇÃO COM INTERVALOS:
        {{string.Join(Environment.NewLine, speechSegments.Select(segment => $"[{FormatTimestamp(segment.Start)} - {FormatTimestamp(segment.End)}] {segment.Text}"))}}
        """;

    private static void ValidateHighlights(IEnumerable<Segment> highlights, IReadOnlyList<SpeechSegment> speechSegments)
    {
        var maximumEnd = speechSegments.Max(segment => segment.End);
        var totalDuration = TimeSpan.Zero;
        foreach (var highlight in highlights)
        {
            if (!TryParseTimestamp(highlight.Start, out var start) ||
                !TryParseTimestamp(highlight.End, out var end) ||
                start >= end || end > maximumEnd)
            {
                throw new InvalidDataException($"Segmento inválido retornado pela API: {highlight.Start} - {highlight.End}.");
            }

            totalDuration += end - start;
        }

        if (totalDuration < TimeSpan.FromMinutes(10) || totalDuration > TimeSpan.FromMinutes(15))
        {
            throw new InvalidDataException(
                $"A API selecionou {totalDuration:mm\\:ss}; a duração precisa ficar entre 10:00 e 15:00.");
        }
    }

    private static string RequiredEnvironmentVariable(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Defina a variável de ambiente {name} antes de executar o pipeline.");

    private static string RemoveMarkdownFence(string value) => value.Trim()
        .Replace("```json", "", StringComparison.OrdinalIgnoreCase)
        .Replace("```", "", StringComparison.Ordinal)
        .Trim();

    private static string ExtractJsonObject(string value)
    {
        var content = RemoveMarkdownFence(value);
        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        if (start < 0 || end < start)
        {
            throw new InvalidDataException($"A API não retornou JSON. Resposta: {content}");
        }

        return content[start..(end + 1)];
    }

    private static bool TryParseTimestamp(string value, out TimeSpan timestamp)
    {
        timestamp = default;
        var parts = value.Split(':');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var hours) ||
            !int.TryParse(parts[1], out var minutes) || !int.TryParse(parts[2], out var seconds) ||
            hours is < 0 or > 999 || minutes is < 0 or > 59 || seconds is < 0 or > 59)
        {
            return false;
        }

        timestamp = TimeSpan.FromHours(hours) + TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
        return true;
    }

    private static string FormatTimestamp(TimeSpan value) =>
        $"{(int)value.TotalHours:D2}:{value.Minutes:D2}:{value.Seconds:D2}";

    private sealed class ChatCompletionResponse
    {
        public List<Choice>? Choices { get; init; }
    }

    private sealed class Choice
    {
        public ChatMessage? Message { get; init; }
    }

    private sealed class ChatMessage
    {
        public string? Content { get; init; }
    }

    private sealed class HighlightResponse
    {
        public List<Segment>? Segments { get; init; }
    }
}
