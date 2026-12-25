using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;

namespace Straylight.Extensions.Debug;

/// <summary>
/// Opens a file at a line in the program its developer writes in: the Visual Studio that is running, else Visual Studio Code, else what
/// the system opens such a file with, or the one the CVar <c>debug.OpenWith</c> names.
/// </summary>
public sealed class SourceOpener
{
    public const string ProgramVariable = "debug.OpenWith";

    // Visual Studio takes no line for a file it is to open while it runs, but by its automation it does. The file and the line are read
    // from the environment, as nothing in them is then read as a command.
    private const string OpenOnWindows = """
        foreach ($version in '18.0', '17.0', '16.0') {
          try { $studio = [Runtime.InteropServices.Marshal]::GetActiveObject("VisualStudio.DTE.$version") } catch { continue }
          $studio.MainWindow.Activate()
          $null = $studio.ItemOperations.OpenFile($env:STRAYLIGHT_FILE)
          $studio.ActiveDocument.Selection.GotoLine([int]$env:STRAYLIGHT_LINE, $true)
          exit
        }
        if (Get-Command code -ErrorAction SilentlyContinue) { code -g "$($env:STRAYLIGHT_FILE):$($env:STRAYLIGHT_LINE)" }
        else { Start-Process -FilePath $env:STRAYLIGHT_FILE }
        """;

    private readonly ConfigVariable _program;
    private readonly LogCategory _log;

    public SourceOpener(ConfigurationManager configuration, LogCategory log)
    {
        _log = log;
        _program = ConfigVariable.CreateText(
            ProgramVariable,
            "What a click on a line of a view's file runs, such as: code -g \"{file}:{line}\"; empty finds Visual Studio, then Visual Studio Code.",
            string.Empty);
        configuration.Add(_program);
    }

    /// <summary>Starts the program and returns at once; one that is not there is told in the log.</summary>
    public void Open(string file, int line)
    {
        ProcessStartInfo start = CreateStart(_program.Text, file, line, OperatingSystem.IsWindows());
        try
        {
            using Process? process = Process.Start(start);
        }
        catch (Win32Exception exception)
        {
            _log.Write(LogLevel.Warning, start.FileName + " could not be started to open " + file + ": " + exception.Message + " " + ProgramVariable + " names another program.");
        }
    }

    internal static ProcessStartInfo CreateStart(string program, string file, int line, bool isWindows)
    {
        string number = line.ToString(CultureInfo.InvariantCulture);
        ProcessStartInfo start = new ProcessStartInfo();
        start.CreateNoWindow = true;
        if (program.Length > 0)
        {
            // The program's name ends at the first space outside quotes.
            int end = program.IndexOf(' ');
            if (program[0] == '"')
            {
                end = program.IndexOf('"', 1) + 1;
            }

            if (end <= 0)
            {
                end = program.Length;
            }

            start.FileName = program.Substring(0, end).Trim('"');
            start.Arguments = program.Substring(end).Trim().Replace("{file}", file, StringComparison.Ordinal).Replace("{line}", number, StringComparison.Ordinal);
            return start;
        }

        if (isWindows)
        {
            start.FileName = "powershell";
            start.ArgumentList.Add("-NoProfile");
            start.ArgumentList.Add("-Command");
            start.ArgumentList.Add(OpenOnWindows);
            start.Environment["STRAYLIGHT_FILE"] = file;
            start.Environment["STRAYLIGHT_LINE"] = number;
            return start;
        }

        start.FileName = "code";
        start.ArgumentList.Add("-g");
        start.ArgumentList.Add(file + ":" + number);
        return start;
    }
}
