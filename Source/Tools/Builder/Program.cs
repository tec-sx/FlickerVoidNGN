using System.Diagnostics;
using System.Globalization;
using FlickerVoid.Tools.Builder.Animation;
using FlickerVoid.Tools.Builder.Formats;
using FlickerVoid.Tools.Builder.Importing;
using FlickerVoid.Tools.Builder.Models;
using FlickerVoid.Tools.Builder.Paintings;
using FlickerVoid.Tools.Builder.Shaders;
using FlickerVoid.Tools.Builder.Textures;
using FlickerVoid.Tools.Builder.Watching;
using FlickerVoid.Tools.ShaderCompiler;

namespace FlickerVoid.Tools.Builder;

/// <summary>
/// Builds a content folder: <c>FlickerVoid.Tools.Builder &lt;source folder&gt; &lt;output folder&gt;</c>, exiting with 1 when a
/// file fails. With <c>--watch &lt;manifest&gt; [--parent &lt;process id&gt;]</c> it keeps the manifest's folders built while they
/// change, until the parent exits.
/// </summary>
internal static class Program
{
    private const string Usage = "Usage: FlickerVoid.Tools.Builder <source folder> <output folder>, or --watch <manifest> [--parent <process id>]";

    private static int Main(string[] args)
    {
        bool watch = (args.Length == 2 || args.Length == 4) && args[0] == "--watch";
        if (args.Length != 2 && !watch)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        using DxcShaderCompiler compiler = new DxcShaderCompiler();
        IAssetImporter[] importers = new IAssetImporter[]
        {
            new ShaderImporter(compiler),
            new MasterImporter(compiler, MasterImporter.EngineShaders),
            new SkipImporter(".hlsl", ".hlsli"),
            new TextureImporter(),
            new PaintingImporter(),
            new ModelImporter(),
            new ClipImporter(),
        };
        AssetBuilder builder = new AssetBuilder(importers);
        if (watch)
        {
            int? parent = null;
            if (args.Length == 4)
            {
                parent = int.Parse(args[3], CultureInfo.InvariantCulture);
            }

            Watch(builder, args[1], parent);
            return 0;
        }

        BuildReport report = builder.Build(args[0], args[1]);
        Print(report);
        if (report.Failed.Count > 0)
        {
            return 1;
        }

        return 0;
    }

    /// <summary>Keeps the manifest's folders built until the parent process exits; at once back when another builder does so already.</summary>
    private static void Watch(AssetBuilder builder, string manifestPath, int? parentId)
    {
        Process? parent = null;
        if (parentId is not null)
        {
            parent = Process.GetProcessById(parentId.Value);
        }

        using ContentWatchLock? watchLock = ContentWatchLock.TryTake(manifestPath);
        if (watchLock is null)
        {
            Console.WriteLine("Another builder already watches these content folders.");
            return;
        }

        ContentBuildManifest manifest = ContentBuildManifest.Read(manifestPath);
        string fullPath = Path.GetFullPath(manifestPath);
        string contentRoot = Path.GetDirectoryName(fullPath)!;
        using ContentWatchBuilder watcher = new ContentWatchBuilder(builder, manifest.Folders, contentRoot);
        Console.WriteLine("Watching " + manifest.Folders.Count + " content folders.");
        while (parent is null || !parent.HasExited)
        {
            IReadOnlyList<BuildReport> reports = watcher.BuildSettled();
            for (int i = 0; i < reports.Count; i++)
            {
                Print(reports[i]);
            }

            Thread.Sleep(20);
        }
    }

    private static void Print(BuildReport report)
    {
        for (int i = 0; i < report.Failed.Count; i++)
        {
            BuildFailure failure = report.Failed[i];
            Console.Error.WriteLine(failure.Path + ": error: " + failure.Message);
        }

        Console.WriteLine("Content: " + report.Built.Count + " built, " + report.Skipped.Count + " up to date, " + report.Removed.Count + " removed, "
            + report.Failed.Count + " failed.");
    }
}
