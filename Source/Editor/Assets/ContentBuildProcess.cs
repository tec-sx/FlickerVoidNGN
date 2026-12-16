using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

using FlickerVoid.Tools.Builder.Formats;

namespace Straylight.Editor.Assets;

/// <summary>
/// Runs the content builder in watch mode beside the editor, over the folders the game's build manifest names, so a file written into
/// the game's content, such as an imported model, is built into the content the game reads; the builder stops with the editor.
/// </summary>
public sealed class ContentBuildProcess : IDisposable
{
    private readonly Process _process;

    private ContentBuildProcess(Process process)
    {
        _process = process;
    }

    /// <summary>Starts the builder watching the manifest in the built content; null without a manifest or when the process can't start.</summary>
    public static ContentBuildProcess? Start(string contentRoot)
    {
        string manifestPath = Path.Combine(contentRoot, ContentBuildManifest.FileName);
        if (!File.Exists(manifestPath))
        {
            return null;
        }

        ContentBuildManifest manifest = ContentBuildManifest.Read(manifestPath);
        ProcessStartInfo start = new ProcessStartInfo(manifest.Dotnet);
        start.UseShellExecute = false;
        start.ArgumentList.Add(manifest.Builder);
        start.ArgumentList.Add("--watch");
        start.ArgumentList.Add(manifestPath);
        start.ArgumentList.Add("--parent");
        string parent = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        start.ArgumentList.Add(parent);
        Process? process;
        try
        {
            process = Process.Start(start);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }

        if (process is null)
        {
            return null;
        }

        return new ContentBuildProcess(process);
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill(true);
        }

        _process.Dispose();
    }
}
