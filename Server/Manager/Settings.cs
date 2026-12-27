namespace Bumpolino.Server;

/// <summary>What the container can be told by environment variables.</summary>
public sealed record Settings
{
    /// <summary>How many games there can be at the same time. Each needs a port of its own.</summary>
    public int MostGames { get; init; } = 8;

    public int MostGamesPerAddress { get; init; } = 2;

    public ushort FirstPort { get; init; } = 7979;

    /// <summary>The Linux build of the game.</summary>
    public string GamePath { get; init; } = "/game/Bumpolino.x86_64";

    /// <summary>Of the game, which has to be the same on all PCs.</summary>
    public string Version { get; init; } = "";

    /// <summary>A game that takes longer to start, or says nothing for longer, is ended.</summary>
    public TimeSpan LongestSilence { get; init; } = TimeSpan.FromSeconds(30);

    public static Settings FromEnvironment()
    {
        var usual = new Settings();
        var path = Environment.GetEnvironmentVariable("GAME_PATH") ?? usual.GamePath;
        // The build puts it beside the game.
        var versionFile = Path.Combine(Path.GetDirectoryName(path) ?? "", "version.txt");
        return usual with
        {
            MostGames = Number("MOST_GAMES", usual.MostGames),
            MostGamesPerAddress = Number("MOST_GAMES_PER_ADDRESS", usual.MostGamesPerAddress),
            FirstPort = (ushort)Number("FIRST_PORT", usual.FirstPort),
            GamePath = path,
            Version = File.Exists(versionFile) ? File.ReadAllText(versionFile).Trim() : ""
        };
    }

    static int Number(string name, int otherwise) => int.TryParse(Environment.GetEnvironmentVariable(name), out var number) && number > 0 ? number : otherwise;
}
