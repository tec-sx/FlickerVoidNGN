using System.Reflection;

namespace Straylight.Tools.Project;

/// <summary>The command <c>straylight</c>, which makes a game's folder and sees to the kits copied into it.</summary>
internal static class Program
{
    private const string Usage = """
        straylight new <Name> [--extensions A,B] [--modules C,D] [--folder F]
            Makes a new game in a folder of its name, here or in F: a floor, a light and a camera, with the engine's extensions and
            kits named switched on, and those they need.

        straylight kit compare
            Lists the game's copied kits, with what changed since in the engine and here.

        straylight kit compare <Name>
            Writes what changed in the engine's kit since, as a patch for your copy (git apply).

        straylight kit copy <Name>...
            Copies the engine's kits of those names into Source where the game has none. The build does it for every module in
            Config/Build.props. Nothing is ever written over a module that is there.

        Run "straylight kit" anywhere in the game's folder.
        """;

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length > 1 && args[0] == "new")
            {
                return MakeGame(args);
            }

            if (args.Length > 2 && args[0] == "kit" && args[1] == "copy")
            {
                return CopyKits(args);
            }

            if (args.Length > 1 && args.Length < 4 && args[0] == "kit" && args[1] == "compare")
            {
                return CompareKits(args);
            }

            Console.Error.WriteLine(Usage);
            return 2;
        }
        catch (Exception exception) when (exception is IOException || exception is InvalidOperationException)
        {
            // Written as a compiler writes an error, so a build and an IDE show it as one.
            Console.Error.WriteLine("straylight : error : " + exception.Message);
            return 1;
        }
    }

    private static int MakeGame(string[] args)
    {
        string engine = FindEngine();
        ProjectCatalog kits = new ProjectCatalog(engine, ProjectCatalog.Kits);
        ProjectCatalog extensions = new ProjectCatalog(engine, ProjectCatalog.Extensions);
        NewGame game = new NewGame(kits, extensions);
        string parent = Directory.GetCurrentDirectory();
        for (int i = 2; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length)
            {
                throw new InvalidOperationException(args[i] + " needs a value.");
            }

            string value = args[i + 1];
            switch (args[i])
            {
                case "--extensions":
                    foreach (string name in Split(value))
                    {
                        game.AddExtension(name);
                    }

                    break;
                case "--modules":
                    foreach (string name in Split(value))
                    {
                        game.AddKit(name);
                    }

                    break;
                case "--folder":
                    parent = value;
                    break;
                default:
                    throw new InvalidOperationException("straylight new has no option " + args[i] + ".");
            }
        }

        string folder = game.Write(parent, args[1]);
        Console.WriteLine("Made " + folder + ". In it, dotnet run --project Source/Game plays the game, and Source/Game/Config says what it is made of.");
        return 0;
    }

    private static int CopyKits(string[] args)
    {
        ProjectCatalog kits = new ProjectCatalog(FindEngine(), ProjectCatalog.Kits);
        KitCopier copier = new KitCopier(kits);
        GameFolder game = FindGame();
        List<string> copied = new List<string>();
        for (int i = 2; i < args.Length; i++)
        {
            copier.Copy(game, args[i], copied);
        }

        foreach (string kit in copied)
        {
            Console.WriteLine("Copied the engine's kit " + kit + " to Source/" + kit + ".");
        }

        return 0;
    }

    private static int CompareKits(string[] args)
    {
        ProjectCatalog kits = new ProjectCatalog(FindEngine(), ProjectCatalog.Kits);
        using KitComparison comparison = new KitComparison(kits, FindGame());
        if (args.Length == 3)
        {
            Console.Write(comparison.Tell(args[2]));
            return 0;
        }

        Console.Write(comparison.Tell());
        return 0;
    }

    private static string[] Split(string names)
    {
        return names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static GameFolder FindGame()
    {
        string current = Directory.GetCurrentDirectory();
        GameFolder? game = GameFolder.Find(current);
        if (game is null)
        {
            throw new InvalidOperationException("No game here: no Source/Game/<Name>.Game.csproj in " + current + " or above it.");
        }

        return game;
    }

    private static string FindEngine()
    {
        Assembly assembly = typeof(Program).Assembly;
        foreach (AssemblyMetadataAttribute metadata in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (metadata.Key == "Engine")
            {
                return metadata.Value!;
            }
        }

        throw new InvalidOperationException("The command was built without its engine's folder.");
    }
}
