namespace Straylight.Tools.Project;

/// <summary>A game on disk: the folder that holds its <c>Source/Game/&lt;Name&gt;.Game.csproj</c>, with a module to a folder in Source.</summary>
public sealed class GameFolder
{
    private const string ProjectEnd = ".Game.csproj";

    public readonly string Root;

    /// <summary>What its projects are named by: <c>Bleeders</c> of <c>Bleeders.Game</c>.</summary>
    public readonly string Name;

    private GameFolder(string root, string name)
    {
        Root = root;
        Name = name;
    }

    /// <summary>The game <paramref name="folder"/> is or lies in; null when it is in none.</summary>
    public static GameFolder? Find(string folder)
    {
        string? root = Path.GetFullPath(folder);
        while (root is not null)
        {
            string gameFolder = Path.Combine(root, "Source", "Game");
            if (Directory.Exists(gameFolder))
            {
                string[] projects = Directory.GetFiles(gameFolder, "*" + ProjectEnd);
                if (projects.Length == 1)
                {
                    string file = Path.GetFileName(projects[0]);
                    string name = file.Substring(0, file.Length - ProjectEnd.Length);
                    return new GameFolder(root, name);
                }
            }

            root = Path.GetDirectoryName(root);
        }

        return null;
    }

    public string GetModuleFolder(string module)
    {
        return Path.Combine(Root, "Source", module);
    }

    public string GetModuleProject(string module)
    {
        return Path.Combine(Root, "Source", module, Name + "." + module + ".csproj");
    }
}
