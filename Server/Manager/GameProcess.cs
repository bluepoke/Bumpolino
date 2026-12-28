using System.Diagnostics;

namespace Bumpolino.Server;

/// <summary>The game itself, started without a display.</summary>
public sealed class GameProcess : IGameProcess
{
    readonly Process process;

    public GameProcess(string path, GameOrder order)
    {
        process = new Process
        {
            EnableRaisingEvents = true,
            StartInfo = new ProcessStartInfo(path)
            {
                // With the usual number of workers, one for each core, eight games took about a quarter more of the processor.
                ArgumentList = { "-batchmode", "-nographics", "-logFile", "-", "-serve", order.Port.ToString(), "-job-worker-count", "1" },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            }
        };
        process.StartInfo.Environment["BUMPOLINO_GAME_ID"] = order.Id;
        // Not as an argument, which the game writes to its log and everybody in the container can see.
        process.StartInfo.Environment["BUMPOLINO_JOIN_CODE"] = order.JoinCode;
        process.OutputDataReceived += (_, line) => Hear(line.Data);
        process.ErrorDataReceived += (_, line) => Hear(line.Data);
        process.Exited += (_, _) => Ended?.Invoke(process.ExitCode);
    }

    public event Action<string>? Said;

    public event Action<int>? Ended;

    public void Start()
    {
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
    }

    public void Kill()
    {
        try { process.Kill(entireProcessTree: true); }
        // It has just ended by itself.
        catch (InvalidOperationException) { }
    }

    void Hear(string? line)
    {
        if (line != null) Said?.Invoke(line);
    }
}
