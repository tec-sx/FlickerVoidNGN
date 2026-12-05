using System.Reflection;
using System.Runtime.InteropServices;

namespace FlickerVoid.Tools.Builder.Models;

/// <summary>The calls of meshoptimizer's C interface the builder makes, as built by <c>Source/Native/MeshOptimizer</c>.</summary>
internal static partial class MeshOptimizerNative
{
    public const string Library = "meshoptimizer";

    /// <summary>Keeps the mesh's open edges where they are, so a part never pulls away from the parts beside it.</summary>
    public const uint LockBorder = 1;

    private static readonly Lock Gate = new();
    private static bool _registered;

    /// <summary>Lets the library be found beside the program, or in the engine's <c>artifacts/native</c> folder above it.</summary>
    public static void Register()
    {
        lock (Gate)
        {
            if (_registered)
            {
                return;
            }

            _registered = true;
            NativeLibrary.SetDllImportResolver(typeof(MeshOptimizerNative).Assembly, Resolve);
        }
    }

    [LibraryImport(Library)]
    public static partial nuint meshopt_simplifyWithAttributes(
        uint[] destination,
        uint[] indices,
        nuint indexCount,
        float[] positions,
        nuint vertexCount,
        nuint positionsStride,
        float[] attributes,
        nuint attributesStride,
        float[] attributeWeights,
        nuint attributeCount,
        nint vertexLock,
        nuint targetIndexCount,
        float targetError,
        uint options,
        out float resultError);

    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (name != Library)
        {
            return 0;
        }

        string file = "libmeshoptimizer.so";
        string rid = "linux-x64";
        if (OperatingSystem.IsWindows())
        {
            file = "meshoptimizer.dll";
            rid = "win-x64";
        }

        string beside = Path.Combine(AppContext.BaseDirectory, file);
        if (File.Exists(beside) && NativeLibrary.TryLoad(beside, out nint loaded))
        {
            return loaded;
        }

        DirectoryInfo? above = new(AppContext.BaseDirectory);
        while (above is not null)
        {
            string path = Path.Combine(above.FullName, "artifacts", "native", rid, file);
            if (File.Exists(path) && NativeLibrary.TryLoad(path, out nint handle))
            {
                return handle;
            }

            above = above.Parent;
        }

        return 0;
    }
}
