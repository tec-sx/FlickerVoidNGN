using Straylight.Framework;

namespace Straylight.Samples.Showcase;

/// <summary>Runs the showcase, twelve levels made of scene files alone; <c>--help</c> lists what it can be started with.</summary>
public static class Program
{
    public static int Main(string[] arguments)
    {
        ShowcaseGame game = new ShowcaseGame();
        return GameProgram.Run(arguments, game);
    }
}
