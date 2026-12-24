using System.Reflection;

namespace Straylight.Tools.Project;

/// <summary>The command <c>straylight</c>, which sees to a game's folder: the kits copied into it, by the build and by hand.</summary>
internal static class Program
{
    private const string Usage = """
        straylight kit copy <Name>...    Copies the engine's kits of those names into Source, where the game has none; the build
                                         does it for every name in Config/Build.props.
        straylight kit compare           Lists the game's copied kits, with what changed since in the engine and here.
        straylight kit compare <Name>    Writes what changed in the engine's kit since, as a patch for your copy (git apply).

        Run it anywhere in the game's folder. Nothing is ever written over a module that is there.
        """;

    private static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            // Written as a compiler writes an error, so a build and an IDE show it as one.
            Console.Error.WriteLine("straylight : error : " + exception.Message);
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        if (args.Length < 2 || args[0] != "kit")
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        string current = Directory.GetCurrentDirectory();
        GameFolder? game = GameFolder.Find(current);
        if (game is null)
        {
            throw new InvalidOperationException("No game here: no Source/Game/<Name>.Game.csproj in " + current + " or above it.");
        }

        KitCatalog kits = new KitCatalog(FindEngine());
        if (args[1] == "copy" && args.Length > 2)
        {
            KitCopier copier = new KitCopier(kits);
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

        if (args[1] == "compare" && args.Length < 4)
        {
            using KitComparison comparison = new KitComparison(kits, game);
            if (args.Length == 3)
            {
                Console.Write(comparison.Tell(args[2]));
                return 0;
            }

            Console.Write(comparison.Tell());
            return 0;
        }

        Console.Error.WriteLine(Usage);
        return 2;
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
