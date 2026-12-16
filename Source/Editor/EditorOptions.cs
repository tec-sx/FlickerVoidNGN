namespace Straylight.Editor;

/// <summary>What the editor opens, from its command line: a project file, the scene to show first, and the Vulkan validation layer.</summary>
public sealed class EditorOptions
{
    public const string Usage = "Usage: Straylight.Editor [<project.slproject>] [--scene <scene file in the content>] [--validation]";

    public string? Project { get; private set; }

    public string? Scene { get; private set; }

    public bool Validation { get; private set; }

    /// <summary>Reads the command line; null with <paramref name="error"/> saying why when it can't.</summary>
    public static EditorOptions? Parse(IReadOnlyList<string> args, out string? error)
    {
        EditorOptions options = new EditorOptions();
        error = null;
        for (int index = 0; index < args.Count; index++)
        {
            string arg = args[index];
            bool hasValue = index + 1 < args.Count;
            if (arg == "--validation")
            {
                options.Validation = true;
            }
            else if (arg == "--scene" && hasValue)
            {
                index++;
                options.Scene = args[index];
            }
            else if (arg.EndsWith(".slproject", StringComparison.OrdinalIgnoreCase))
            {
                options.Project = Path.GetFullPath(arg);
            }
            else
            {
                error = "Unknown or incomplete option " + arg + ". " + Usage;
                return null;
            }
        }

        if (options.Scene is not null && options.Project is null)
        {
            error = "--scene needs a project. " + Usage;
            return null;
        }

        return options;
    }
}
