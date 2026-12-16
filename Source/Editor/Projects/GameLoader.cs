using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

using Straylight.Framework;

namespace Straylight.Editor.Projects;

/// <summary>
/// Builds the game's project and loads its assembly into the editor, so the editor makes the game as its program does, through
/// the game's <see cref="GameSetup"/>. The Straylight assemblies the editor already holds serve the game too.
/// </summary>
public static class GameLoader
{
    /// <summary>Builds the game's project and gives its assembly's path; a failed build throws <see cref="InvalidOperationException"/> with the build's output.</summary>
    public static string Build(string gameProject)
    {
        string output = RunDotnet("build \"" + gameProject + "\" -c Debug -p:UseAppHost=false -nologo -v q");
        string targetPath = RunDotnet("msbuild \"" + gameProject + "\" -p:Configuration=Debug -p:UseAppHost=false -getProperty:TargetPath -nologo").Trim();
        if (targetPath.Length == 0 || !File.Exists(targetPath))
        {
            throw new InvalidOperationException("The game built, but its assembly was not found.\n" + output);
        }

        return targetPath;
    }

    /// <summary>The folder of built content beside the game's assembly.</summary>
    public static string GetBuiltContent(string assemblyPath)
    {
        string folder = Path.GetDirectoryName(assemblyPath) ?? string.Empty;
        return Path.Combine(folder, "Content");
    }

    /// <summary>Loads the assembly, and makes the first <see cref="GameSetup"/> in it; one with none throws <see cref="InvalidOperationException"/>.</summary>
    public static GameSetup CreateSetup(string assemblyPath)
    {
        string fullPath = Path.GetFullPath(assemblyPath);
        GameFolderResolver resolver = new GameFolderResolver(Path.GetDirectoryName(fullPath) ?? string.Empty);
        AssemblyLoadContext.Default.Resolving += resolver.Resolve;
        AssemblyLoadContext.Default.ResolvingUnmanagedDll += resolver.ResolveNative;
        resolver.LoadNativeLibraries();
        Assembly assembly = LoadOnce(fullPath);
        return CreateSetup(assembly);
    }

    /// <summary>Makes the first <see cref="GameSetup"/> of the assembly with a constructor taking nothing.</summary>
    public static GameSetup CreateSetup(Assembly assembly)
    {
        Type[] types = assembly.GetTypes();
        for (int index = 0; index < types.Length; index++)
        {
            Type type = types[index];
            if (type.IsAbstract || !typeof(GameSetup).IsAssignableFrom(type))
            {
                continue;
            }

            ConstructorInfo? constructor = type.GetConstructor(Type.EmptyTypes);
            if (constructor is null)
            {
                continue;
            }

            object made = constructor.Invoke(null);
            return (GameSetup)made;
        }

        throw new InvalidOperationException(assembly.GetName().Name + " has no GameSetup the editor can make.");
    }

    private static Assembly LoadOnce(string fullPath)
    {
        AssemblyName name = AssemblyName.GetAssemblyName(fullPath);
        foreach (Assembly loaded in AssemblyLoadContext.Default.Assemblies)
        {
            if (string.Equals(loaded.GetName().Name, name.Name, StringComparison.Ordinal))
            {
                return loaded;
            }
        }

        return AssemblyLoadContext.Default.LoadFromAssemblyPath(fullPath);
    }

    private static string RunDotnet(string arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo("dotnet", arguments);
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.UseShellExecute = false;
        using Process? process = Process.Start(start);
        if (process is null)
        {
            throw new InvalidOperationException("dotnet could not be started.");
        }

        string output = process.StandardOutput.ReadToEnd();
        string errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("dotnet " + arguments + " failed:\n" + output + errors);
        }

        return output;
    }

    /// <summary>Finds the game's own references, such as extensions the editor does not hold, in the game's folder.</summary>
    private sealed class GameFolderResolver
    {
        private readonly string _folder;

        public GameFolderResolver(string folder)
        {
            _folder = folder;
        }

        public Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
        {
            string path = Path.Combine(_folder, name.Name + ".dll");
            if (!File.Exists(path))
            {
                return null;
            }

            return context.LoadFromAssemblyPath(path);
        }

        /// <summary>
        /// Loads the native libraries of the game's runtime folder ahead, so a library a package opens by its own loader, by name,
        /// finds the one already loaded, as it would beside the game's own program.
        /// </summary>
        public void LoadNativeLibraries()
        {
            string runtime = GetRuntime();
            string folder = Path.Combine(_folder, "runtimes", runtime, "native");
            if (!Directory.Exists(folder))
            {
                return;
            }

            string[] files = Directory.GetFiles(folder);
            for (int index = 0; index < files.Length; index++)
            {
                IntPtr handle;
                NativeLibrary.TryLoad(files[index], out handle);
            }
        }

        /// <summary>Finds a native library beside the game or in its runtime's folder, as the game's own program would.</summary>
        public IntPtr ResolveNative(Assembly assembly, string name)
        {
            string runtime = GetRuntime();
            string[] folders = new string[] { _folder, Path.Combine(_folder, "runtimes", runtime, "native") };
            string[] files = new string[] { name, name + ".so", "lib" + name + ".so", name + ".dll", "lib" + name + ".dylib" };
            for (int folder = 0; folder < folders.Length; folder++)
            {
                for (int file = 0; file < files.Length; file++)
                {
                    string path = Path.Combine(folders[folder], files[file]);
                    IntPtr handle;
                    if (File.Exists(path) && NativeLibrary.TryLoad(path, out handle))
                    {
                        return handle;
                    }
                }
            }

            return IntPtr.Zero;
        }

        private static string GetRuntime()
        {
            string system = "linux";
            if (OperatingSystem.IsWindows())
            {
                system = "win";
            }
            else if (OperatingSystem.IsMacOS())
            {
                system = "osx";
            }

            string architecture = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
            return system + "-" + architecture;
        }
    }
}
