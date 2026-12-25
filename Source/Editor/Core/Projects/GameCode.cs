using System.Reflection;
using System.Runtime.InteropServices;

using Straylight.Framework;

namespace Straylight.Editor.Core.Projects;

/// <summary>
/// The game's built code, loaded apart so a rebuild can replace it: its <see cref="GameSetup"/>, made anew for each game the
/// editor starts, and the native libraries its packages bring, loaded first as some open theirs by name.
/// </summary>
public sealed class GameCode
{
    private readonly GameLoadContext? _context;
    private readonly ConstructorInfo _setup;
    private readonly string _builtContent;

    private GameCode(GameLoadContext? context, ConstructorInfo setup, string program, string builtContent)
    {
        _context = context;
        _setup = setup;
        _builtContent = builtContent;
        Program = program;
    }

    /// <summary>The built game assembly.</summary>
    public string Program { get; }

    /// <summary>The built content folder beside the game assembly.</summary>
    public string BuiltContent
    {
        get { return _builtContent; }
    }

    public static GameCode Load(string program)
    {
        string fullPath = Path.GetFullPath(program);
        string folder = Path.GetDirectoryName(fullPath) ?? string.Empty;
        LoadNativeLibraries(folder);
        GameLoadContext context = new GameLoadContext(fullPath);
        Assembly game = context.LoadCopy(fullPath);
        Type[] types = game.GetTypes();
        for (int index = 0; index < types.Length; index++)
        {
            Type type = types[index];
            if (type.IsAbstract || !typeof(GameSetup).IsAssignableFrom(type))
            {
                continue;
            }

            ConstructorInfo? constructor = type.GetConstructor(Type.EmptyTypes);
            if (constructor is not null)
            {
                string content = Path.Combine(folder, "Content");
                return new GameCode(context, constructor, fullPath, content);
            }
        }

        context.Unload();
        throw new InvalidOperationException(game.GetName().Name + " has no GameSetup with a constructor the editor can call.");
    }

    /// <summary>Code already loaded, such as a test's own game: the setup type needs a constructor with no parameters.</summary>
    public static GameCode FromType(Type setup, string builtContent)
    {
        ConstructorInfo? constructor = setup.GetConstructor(Type.EmptyTypes);
        if (constructor is null || !typeof(GameSetup).IsAssignableFrom(setup))
        {
            throw new ArgumentException(setup.Name + " is no GameSetup with a constructor the editor can call.", nameof(setup));
        }

        string program = setup.Assembly.Location;
        return new GameCode(null, constructor, program, builtContent);
    }

    /// <summary>A new setup of the game, which the game made from it disposes.</summary>
    public GameSetup CreateSetup()
    {
        object made = _setup.Invoke(null);
        return (GameSetup)made;
    }

    public void Unload()
    {
        if (_context is not null)
        {
            _context.Unload();
        }
    }

    /// <summary>Loads every native library of the game's packages for this machine, so those opened by name are found.</summary>
    private static void LoadNativeLibraries(string folder)
    {
        string runtime = GetRuntime();
        string native = Path.Combine(folder, "runtimes", runtime, "native");
        if (!Directory.Exists(native))
        {
            return;
        }

        string[] files = Directory.GetFiles(native);
        for (int index = 0; index < files.Length; index++)
        {
            IntPtr handle;
            NativeLibrary.TryLoad(files[index], out handle);
        }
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
