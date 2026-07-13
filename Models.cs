namespace AIEditor;

public sealed class Segment
{
    public string Start { get; init; } = "";
    public string End { get; init; } = "";
    public string? Reason { get; init; }
}

public sealed class SpeechSegment
{
    public required TimeSpan Start { get; init; }
    public required TimeSpan End { get; init; }
    public required string Text { get; init; }
}
