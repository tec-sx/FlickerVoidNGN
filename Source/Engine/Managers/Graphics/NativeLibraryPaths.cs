using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

using Silk.NET.Core.Loader;

namespace Straylight.Engine.Managers.Graphics;

/// <summary>
/// Lets Silk.NET find native libraries in the program's runtimes/&lt;os&gt;-&lt;arch&gt;/native folder, which it guesses from the
/// distribution's runtime identifier and misses on distributions it does not list.
/// </summary>
internal static class NativeLibraryPaths
{
    private static int _added;

    /// <summary>Adds the lookup once; called before Silk.NET loads its first native library.</summary>
    public static void AddRuntimesFolder()
    {
        if (Interlocked.Exchange(ref _added, 1) == 1)
        {
            return;
        }

        DefaultPathResolver? resolver = PathResolver.Default as DefaultPathResolver;
        if (resolver != null)
        {
            resolver.Resolvers.Add(FindInRuntimesFolder);
        }
    }

    private static IEnumerable<string> FindInRuntimesFolder(string name)
    {
        string fileName = Path.GetFileName(name);
        string path = Path.Combine(AppContext.BaseDirectory, "runtimes", GetPortableRuntimeIdentifier(), "native", fileName);
        if (File.Exists(path))
        {
            return new string[] { path };
        }

        return Array.Empty<string>();
    }

    /// <summary>The runtime identifier NuGet packages ship native libraries under, such as linux-x64 or win-arm64.</summary>
    private static string GetPortableRuntimeIdentifier()
    {
        string os = "linux";
        if (OperatingSystem.IsWindows())
        {
            os = "win";
        }
        else if (OperatingSystem.IsMacOS())
        {
            os = "osx";
        }

        string architecture = "x64";
        switch (RuntimeInformation.ProcessArchitecture)
        {
            case Architecture.Arm64:
                architecture = "arm64";
                break;
            case Architecture.X86:
                architecture = "x86";
                break;
        }

        return os + "-" + architecture;
    }
}
