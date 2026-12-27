using System.Text.Json;

namespace Bumpolino.Server;

/// <summary>What a running game says about itself, as a line of its output that begins with the mark.</summary>
public sealed record GameState(int PCs, int Players, bool IsRaceRunning)
{
    public const string Mark = "@game ";

    /// <summary>At the beginning of what it wants to have in the log.</summary>
    public const string LogMark = "@log ";

    /// <returns>Null if the line is something else.</returns>
    public static GameState? Read(string line)
    {
        if (!line.StartsWith(Mark, StringComparison.Ordinal)) return null;
        try { return JsonSerializer.Deserialize<GameState>(line.AsSpan(Mark.Length), JsonSerializerOptions.Web); }
        catch (JsonException) { return null; }
    }
}
