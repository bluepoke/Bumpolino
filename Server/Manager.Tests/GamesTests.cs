using Microsoft.Extensions.Logging;

namespace Bumpolino.Server.Tests;

/// <summary>How games come and go on the Server.</summary>
public class GamesTests
{
    readonly List<PretendedProcess> started = [];
    readonly PretendedTime time = new();
    readonly Notes notes = new();

    [Fact]
    public async Task A_game_is_in_the_list_as_long_as_somebody_is_in_it()
    {
        var games = Server();
        var order = await Create(games, "Kitchen");
        Assert.Equal(7979, order.Port);
        Assert.Empty(games.Listed);

        started[0].Say("""@game {"pcs":2,"players":3,"isRaceRunning":true}""");
        Assert.Equal([new ListedGame(order.Id, "Kitchen", 7979, 3, true, false)], games.Listed);

        started[0].Say("""@game {"pcs":1,"players":0}""");
        Assert.Single(games.Listed);
        started[0].Say("""@game {"pcs":0,"players":0}""");
        Assert.Single(games.Listed); // It may only have lost the connection.

        started[0].End(0);
        Assert.Empty(games.Listed);
        Assert.Equal(7979, (await Create(games, "Kitchen")).Port);
    }

    [Fact]
    public async Task A_crash_only_ends_one_game_and_frees_its_name_and_port()
    {
        var games = Server();
        await Create(games, "Kitchen", from: "a");
        await Create(games, "Garden", from: "b");
        foreach (var game in started) game.Say("""@game {"pcs":1,"players":1}""");
        started[0].Say("Segmentation fault");
        started[0].End(139);
        Assert.Equal(["Garden"], games.Listed.Select(game => game.Name));
        Assert.Contains("Segmentation fault", notes.All);
        Assert.Equal(7979, (await Create(games, "Kitchen", from: "a")).Port);
    }

    [Fact]
    public async Task No_two_games_have_the_same_name()
    {
        var games = Server();
        await Create(games, "Kitchen");
        Assert.Equal(Refusal.NameTaken, (await games.Create(" KITCHEN ", "", "b")).refusal);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("{}", "")]
    [InlineData("Kitchen", "abc")]
    [InlineData("Kitchen", "ABC")]
    [InlineData("Kitchen", "ABCDEFGHI")]
    public async Task Nothing_starts_without_a_proper_name_and_Join_Code(string name, string code)
    {
        Assert.Equal(Refusal.Invalid, (await Server().Create(name, code, "a")).refusal);
        Assert.Empty(started);
    }

    [Fact]
    public async Task There_are_only_as_many_games_as_the_Server_can_hold()
    {
        var games = Server(new Settings { MostGames = 2 });
        await Create(games, "One", from: "a");
        await Create(games, "Two", from: "b");
        Assert.Equal(Refusal.ServerFull, (await games.Create("Three", "", "c")).refusal);
        Assert.Equal([7979, 7980], started.Select(game => (int)game.Order.Port));
    }

    [Fact]
    public async Task Nobody_uses_up_all_places()
    {
        var games = Server();
        await Create(games, "One");
        await Create(games, "Two");
        Assert.Equal(Refusal.TooManyGames, (await games.Create("Three", "", "a")).refusal);
        await Create(games, "Three", from: "b");
    }

    [Fact]
    public async Task A_Join_Code_is_neither_in_the_list_nor_in_the_log()
    {
        var games = Server();
        await Create(games, "Kitchen", code: "SECRET");
        started[0].Say("""@game {"pcs":1,"players":1}""");
        Assert.True(games.Listed.Single().IsProtected);
        Assert.Equal("SECRET", started[0].Order.JoinCode);
        Assert.DoesNotContain("SECRET", games.Listed.Single().ToString());
        Assert.DoesNotContain("SECRET", notes.All);
    }

    [Fact]
    public async Task A_game_that_hangs_is_ended()
    {
        var games = Server();
        await Create(games, "Kitchen");
        started[0].Say("""@game {"pcs":1,"players":1}""");
        time.Now += TimeSpan.FromSeconds(29);
        games.EndSilentOnes();
        Assert.Single(games.Listed);
        time.Now += TimeSpan.FromSeconds(2);
        games.EndSilentOnes();
        Assert.Empty(games.Listed);
    }

    [Fact]
    public async Task Whoever_creates_a_game_that_does_not_start_is_told_so()
    {
        var games = Server();
        var creating = games.Create("Kitchen", "", "a");
        started[0].End(1);
        Assert.Equal(Refusal.CannotStart, (await creating).refusal);

        PretendedProcess.IsMissing = true;
        try { Assert.Equal(Refusal.CannotStart, (await games.Create("Kitchen", "", "a")).refusal); }
        finally { PretendedProcess.IsMissing = false; }
    }

    [Fact]
    public async Task A_game_that_nobody_waits_for_any_more_does_not_keep_its_name()
    {
        var games = Server();
        using var patience = new CancellationTokenSource();
        var creating = games.Create("Kitchen", "", "a", patience.Token);
        patience.Cancel();
        Assert.Equal(Refusal.CannotStart, (await creating).refusal);
        await Create(games, "Kitchen");
    }

    [Fact]
    public async Task The_log_tells_what_a_game_reports()
    {
        await Create(Server(), "Kitchen");
        started[0].Say("@log PC 2 joined");
        Assert.Contains("Game \"Kitchen\": PC 2 joined", notes.All);
        started[0].Say("@game nonsense");
        started[0].Say("whatever");
    }

    Games Server(Settings? settings = null) => new(settings ?? new Settings(), order =>
    {
        var process = new PretendedProcess(order);
        started.Add(process);
        return process;
    }, time, notes);

    async Task<GameOrder> Create(Games games, string name, string code = "", string from = "a")
    {
        var creating = games.Create(name, code, from);
        Assert.False(creating.IsCompleted, "waits until the game is ready");
        started[^1].Say("""@game {"players":0,"isRaceRunning":false}""");
        var (order, refusal) = await creating;
        Assert.Equal(Refusal.None, refusal);
        return order!;
    }

    sealed class PretendedProcess(GameOrder order) : IGameProcess
    {
        [ThreadStatic] public static bool IsMissing;

        public GameOrder Order => order;
        public event Action<string>? Said;
        public event Action<int>? Ended;

        public void Start()
        {
            if (IsMissing) throw new FileNotFoundException();
        }

        public void Kill() => End(137);
        public void Say(string line) => Said?.Invoke(line);
        public void End(int exitCode) => Ended?.Invoke(exitCode);
    }

    sealed class PretendedTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    sealed class Notes : ILogger<Games>
    {
        public string All { get; private set; } = "";
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> format) => All += format(state, exception) + "\n";
    }
}
