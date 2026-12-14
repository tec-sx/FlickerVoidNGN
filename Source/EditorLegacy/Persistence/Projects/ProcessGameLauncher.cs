using System.Diagnostics;

namespace FlickerVoid.EditorLegacy.Persistence.Projects;

/// <summary>Starts a built game with <c>dotnet &lt;program&gt;.dll</c>, or an executable directly, in its own folder.</summary>
public sealed class ProcessGameLauncher : IGameLauncher
{
    public void Launch(string program, IReadOnlyList<string> arguments)
    {
        ProcessStartInfo start = Describe(program, arguments);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException($"{program} could not be started.");
    }

    public RunningGame Start(string program, IReadOnlyList<string> arguments)
    {
        ProcessStartInfo start = Describe(program, arguments);
        start.RedirectStandardOutput = true;
        TaskCompletionSource shown = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Process process = new() { StartInfo = start, EnableRaisingEvents = true };

        // The output is read to its end, as a full pipe would stop the game; only the ready line means anything here.
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data == RunningGame.ReadyLine)
            {
                shown.TrySetResult();
            }
        };
        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException($"{program} could not be started.");
        }

        process.BeginOutputReadLine();
        Task exited = WaitForExit(process, shown);
        return new RunningGame(shown.Task, exited);
    }

    private static async Task WaitForExit(Process process, TaskCompletionSource shown)
    {
        using (process)
        {
            await process.WaitForExitAsync().ConfigureAwait(false);
        }

        shown.TrySetResult();
    }

    private static ProcessStartInfo Describe(string program, IReadOnlyList<string> arguments)
    {
        ProcessStartInfo start = new(program) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(program)! };
        if (program.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            start.FileName = "dotnet";
            start.ArgumentList.Add(program);
        }

        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }
}
