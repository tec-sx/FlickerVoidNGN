using System;
using System.Globalization;
using System.IO;

namespace Straylight.Engine.Services.Logging;

/// <summary>
/// A program's log files in the user's data folder: this run's (<c>Game.log</c>) and the four runs before it (<c>Game.1.log</c>, the
/// last, to <c>Game.4.log</c>), so the log of a run that ended badly is still there after the next start.
/// </summary>
public static class RunLogs
{
    /// <summary>The runs whose logs are kept, this one included.</summary>
    public const int Kept = 5;

    /// <summary>Days a log written beside the others by a second run at the same time is kept.</summary>
    private const int SideLogDays = 7;

    /// <summary>The folder of a program's logs: <c>Straylight/&lt;program&gt;/Logs</c> in the user's local application data.</summary>
    public static string GetFolder(string program)
    {
        string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (data.Length == 0)
        {
            data = Path.GetTempPath();
        }

        string full = Path.GetFullPath(data);
        return Path.Combine(full, "Straylight", program, "Logs");
    }

    /// <summary>Opens this run's log for the program in the user's data folder; null where no file can be made there.</summary>
    public static FileLogOutput? TryOpen(string program)
    {
        string folder = GetFolder(program);
        return TryOpen(folder, program);
    }

    /// <summary>
    /// Moves the logs of the runs before one place on and opens this run's. While another run of the program still writes its own, this
    /// one writes a file named by its process instead. Null, never an exception, where no file can be made: a program starts without
    /// its log file rather than not at all.
    /// </summary>
    public static FileLogOutput? TryOpen(string folder, string name)
    {
        string path = Path.Combine(folder, name + ".log");
        try
        {
            Directory.CreateDirectory(folder);
            if (!IsHeld(path))
            {
                MoveOn(folder, name);
                DeleteOldSideLogs(folder, name);
                return new FileLogOutput(path);
            }
        }
        catch (Exception exception) when (IsFilesProblem(exception))
        {
        }

        string process = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        string own = Path.Combine(folder, name + "-" + process + ".log");
        try
        {
            if (IsHeld(own))
            {
                long ticks = DateTime.UtcNow.Ticks;
                string stamp = ticks.ToString(CultureInfo.InvariantCulture);
                own = Path.Combine(folder, name + "-" + process + "-" + stamp + ".log");
            }

            return new FileLogOutput(own);
        }
        catch (Exception exception) when (IsFilesProblem(exception))
        {
            return null;
        }
    }

    private static bool IsFilesProblem(Exception exception)
    {
        return exception is IOException || exception is UnauthorizedAccessException || exception is NotSupportedException || exception is ArgumentException;
    }

    /// <summary>Whether a running program has the file open: a log is opened so that nobody else may write it.</summary>
    private static bool IsHeld(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            stream.Dispose();
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    private static void MoveOn(string folder, string name)
    {
        string oldest = GetPath(folder, name, Kept - 1);
        File.Delete(oldest);
        for (int run = Kept - 2; run >= 0; run--)
        {
            string from = GetPath(folder, name, run);
            if (File.Exists(from))
            {
                string to = GetPath(folder, name, run + 1);
                File.Move(from, to, true);
            }
        }
    }

    /// <summary>The log of the run that many runs ago; 0 is this run's.</summary>
    private static string GetPath(string folder, string name, int runsAgo)
    {
        if (runsAgo == 0)
        {
            return Path.Combine(folder, name + ".log");
        }

        string number = runsAgo.ToString(CultureInfo.InvariantCulture);
        return Path.Combine(folder, name + "." + number + ".log");
    }

    private static void DeleteOldSideLogs(string folder, string name)
    {
        DateTime oldest = DateTime.UtcNow.AddDays(-SideLogDays);
        string[] side = Directory.GetFiles(folder, name + "-*.log");
        for (int index = 0; index < side.Length; index++)
        {
            DateTime written = File.GetLastWriteTimeUtc(side[index]);
            if (written < oldest && !IsHeld(side[index]))
            {
                File.Delete(side[index]);
            }
        }
    }
}
