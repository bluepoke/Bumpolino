namespace Bumpolino.Server;

/// <summary>One running game.</summary>
public interface IGameProcess
{
    /// <summary>For each line that it writes.</summary>
    event Action<string> Said;

    /// <summary>With the exit code. 0 if it ended by itself because nobody was left.</summary>
    event Action<int> Ended;

    /// <summary>To be called once somebody listens to both events.</summary>
    void Start();

    void Kill();
}

/// <summary>What a game has to know when it starts.</summary>
/// <param name="Id">Tells it apart from an older one of the same name.</param>
/// <param name="JoinCode">Empty if everybody can join.</param>
public sealed record GameOrder(string Id, string Name, string JoinCode, ushort Port);
