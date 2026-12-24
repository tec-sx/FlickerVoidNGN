using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Straylight.Framework;

/// <summary>
/// The content builder watching the game's source folders for <c>--watch</c>, so a file saved there is built into the content the game
/// reads while it plays; it stops with the game. A development build names the builder beside its content, a published game doesn't.
/// </summary>
internal sealed class ContentWatch : IDisposable
{
    private const string ManifestName = ".content-build";
    private const string DotnetKey = "dotnet=";
    private const string BuilderKey = "builder=";

    private readonly Process _builder;

    private ContentWatch(Process builder)
    {
        _builder = builder;
    }

    public static ContentWatch Start(string content)
    {
        string manifest = Path.Combine(content, ManifestName);
        if (!File.Exists(manifest))
        {
            throw new FormatException("--watch needs a game built on this computer: " + manifest + " is missing.");
        }

        string dotnet = string.Empty;
        string builder = string.Empty;
        string[] lines = File.ReadAllLines(manifest);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith(DotnetKey, StringComparison.Ordinal))
            {
                dotnet = lines[i].Substring(DotnetKey.Length);
            }
            else if (lines[i].StartsWith(BuilderKey, StringComparison.Ordinal))
            {
                builder = lines[i].Substring(BuilderKey.Length);
            }
        }

        ProcessStartInfo start = new ProcessStartInfo(dotnet);
        start.ArgumentList.Add(builder);
        start.ArgumentList.Add("--watch");
        start.ArgumentList.Add(manifest);
        start.ArgumentList.Add("--parent");
        start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        Process? process = Process.Start(start);
        if (process is null)
        {
            throw new FormatException("--watch could not start the content builder, " + builder + ".");
        }

        return new ContentWatch(process);
    }

    public void Dispose()
    {
        if (!_builder.HasExited)
        {
            _builder.Kill(true);
        }

        _builder.Dispose();
    }
}
