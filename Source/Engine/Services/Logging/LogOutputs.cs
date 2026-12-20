namespace Straylight.Engine.Services.Logging;

/// <summary>The outputs a program gives its log unless it wants others.</summary>
public static class LogOutputs
{
    /// <summary>
    /// The terminal and this run's log file in the user's data folder (<see cref="RunLogs"/>), named by the program; the terminal
    /// alone where no file can be made there.
    /// </summary>
    public static ILogOutput[] ForProgram(string program)
    {
        ConsoleLogOutput console = new ConsoleLogOutput();
        FileLogOutput? file = RunLogs.TryOpen(program);
        if (file == null)
        {
            return new ILogOutput[] { console };
        }

        return new ILogOutput[] { console, file };
    }
}
