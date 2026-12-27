using Bumpolino.Rules;

namespace Bumpolino.Server;

/// <summary>Starts a game when somebody creates one, keeps the list of them, and tidies up when they end.</summary>
public sealed class Games(Settings settings, Func<GameOrder, IGameProcess> prepare, TimeProvider time, ILogger<Games> log)
{
    const int LinesToRemember = 20;

    readonly Lock access = new();
    readonly List<Game> all = [];

    /// <summary>
    /// In the order in which they were created, so that the list doesn't jump. A new game is only part of it once somebody
    /// has come into it, so that the PC that has created it is the first one there and leads it. It stays until it ends, so
    /// that the last PC finds it again after it has lost the connection.
    /// </summary>
    public IReadOnlyList<ListedGame> Listed
    {
        get
        {
            lock (access)
                return all.Where(game => game.WasUsed)
                    .Select(game => new ListedGame(game.Order.Id, game.Order.Name, game.Order.Port, game.State!.Players, game.State.IsRaceRunning, game.Order.JoinCode != "")).ToArray();
        }
    }

    /// <param name="address">Where the PC is that wants it.</param>
    /// <param name="givenUp">Ends the game if nobody waits for it any more.</param>
    /// <returns>The game, as soon as it can be joined, or why there is none.</returns>
    public async Task<(GameOrder? order, Refusal refusal)> Create(string? name, string? joinCode, string address, CancellationToken givenUp = default)
    {
        Game game;
        lock (access)
        {
            var refusal = Check(name = GameName.Clean(name ?? ""), joinCode ??= "", address);
            if (refusal != Refusal.None) return (null, refusal);
            var port = Enumerable.Range(settings.FirstPort, settings.MostGames).First(port => all.All(other => other.Order.Port != port));
            var order = new GameOrder(Guid.NewGuid().ToString("N"), name, joinCode, (ushort)port);
            game = new Game(order, address, prepare(order), time.GetUtcNow());
            all.Add(game);
        }
        game.Process.Said += line => Hear(game, line);
        game.Process.Ended += exitCode => Remove(game, exitCode);
        log.LogInformation("Game \"{Name}\" on port {Port} is starting{Protected}", game.Order.Name, game.Order.Port, joinCode == "" ? "" : ", protected");
        try { game.Process.Start(); }
        catch (Exception exception)
        {
            log.LogError(exception, "The game can't be started");
            Remove(game, exitCode: -1);
        }
        using var giveUp = givenUp.Register(() =>
        {
            log.LogInformation("Game \"{Name}\" is not wanted any more", game.Order.Name);
            game.IsGivenUp = true;
            game.Process.Kill();
        });
        return await game.Ready.Task ? (game.Order, Refusal.None) : (null, Refusal.CannotStart);
    }

    /// <summary>Ends those that say nothing any more. To be called every few seconds.</summary>
    public void EndSilentOnes()
    {
        Game[] silent;
        lock (access) silent = all.Where(game => time.GetUtcNow() - game.HeardAt > settings.LongestSilence).ToArray();
        foreach (var game in silent)
        {
            log.LogWarning("Game \"{Name}\" does not answer any more", game.Order.Name);
            game.Process.Kill();
        }
    }

    public void EndAll()
    {
        Game[] running;
        lock (access) running = all.ToArray();
        foreach (var game in running) game.Process.Kill();
    }

    Refusal Check(string name, string joinCode, string address) =>
        name == "" || joinCode != "" && !JoinCode.IsValid(joinCode) ? Refusal.Invalid
        : all.Any(game => GameName.AreSame(game.Order.Name, name)) ? Refusal.NameTaken
        : all.Count >= settings.MostGames ? Refusal.ServerFull
        : all.Count(game => game.Address == address) >= settings.MostGamesPerAddress ? Refusal.TooManyGames
        : Refusal.None;

    void Hear(Game game, string line)
    {
        var state = GameState.Read(line);
        lock (access)
        {
            if (state != null)
            {
                (game.State, game.HeardAt) = (state, time.GetUtcNow());
                game.WasUsed |= state.PCs > 0;
            }
            else
            {
                game.LastLines.Enqueue(line);
                if (game.LastLines.Count > LinesToRemember) game.LastLines.Dequeue();
            }
        }
        if (state != null) game.Ready.TrySetResult(true);
        else if (line.StartsWith(GameState.LogMark, StringComparison.Ordinal)) log.LogInformation("Game \"{Name}\": {Line}", game.Order.Name, line[GameState.LogMark.Length..]);
    }

    void Remove(Game game, int exitCode)
    {
        string[] lines;
        lock (access)
        {
            if (!all.Remove(game)) return;
            lines = game.LastLines.ToArray();
        }
        game.Ready.TrySetResult(false);
        if (exitCode == 0 || game.IsGivenUp) log.LogInformation("Game \"{Name}\" has ended", game.Order.Name);
        else log.LogError("Game \"{Name}\" has crashed with code {ExitCode}. Its last words:\n{Lines}", game.Order.Name, exitCode, string.Join('\n', lines));
    }

    sealed class Game(GameOrder order, string address, IGameProcess process, DateTimeOffset now)
    {
        public GameOrder Order => order;
        public string Address => address;
        public IGameProcess Process => process;
        public TaskCompletionSource<bool> Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Queue<string> LastLines { get; } = new();

        /// <summary>Null until it can be joined.</summary>
        public GameState? State { get; set; }

        /// <summary>Whether a PC has ever been in it.</summary>
        public bool WasUsed { get; set; }

        /// <summary>Whether it was ended because nobody waits for it any more.</summary>
        public bool IsGivenUp { get; set; }

        public DateTimeOffset HeardAt { get; set; } = now;
    }
}

/// <summary>A game as the PCs see it. It never tells the Join Code.</summary>
public sealed record ListedGame(string Id, string Name, ushort Port, int Players, bool IsRaceRunning, bool IsProtected);

/// <summary>Why a game was not created.</summary>
public enum Refusal
{
    None,
    Invalid,
    NameTaken,
    ServerFull,

    /// <summary>There are enough from the same address.</summary>
    TooManyGames,
    DifferentVersion,
    CannotStart
}
