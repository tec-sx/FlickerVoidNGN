using Straylight.Framework;

namespace Template;

/// <summary>Runs Template; <c>--help</c> lists what it can be started with.</summary>
public static class Program
{
    public static int Main(string[] arguments)
    {
        TemplateGame game = new TemplateGame();
        return GameProgram.Run(arguments, game);
    }
}
