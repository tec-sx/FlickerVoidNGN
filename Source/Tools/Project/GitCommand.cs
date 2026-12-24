using System.Diagnostics;

namespace Straylight.Tools.Project;

/// <summary>Runs git in a folder and keeps what it wrote.</summary>
public static class GitCommand
{
    /// <summary>What git wrote; null when it isn't installed or its exit code is above <paramref name="mostExitCode"/> (1 is "there are differences" of a diff).</summary>
    public static string? Run(string folder, int mostExitCode, params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo("git", arguments);
        start.WorkingDirectory = folder;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        try
        {
            using Process process = Process.Start(start)!;
            Task<string> errors = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            errors.Wait();
            process.WaitForExit();
            if (process.ExitCode > mostExitCode)
            {
                return null;
            }

            return output;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
