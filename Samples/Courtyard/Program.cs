using Straylight.Framework;

namespace Straylight.Samples.Courtyard;

/// <summary>Runs the courtyard, a game on every kit; <c>--help</c> lists what it can be started with.</summary>
public static class Program
{
    public static int Main(string[] arguments)
    {
        CourtyardGame game = new CourtyardGame();
        return GameProgram.Run(arguments, game);
    }
}
