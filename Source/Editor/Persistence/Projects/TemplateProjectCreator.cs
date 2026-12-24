using Straylight.Framework;

namespace Straylight.Editor.Persistence.Projects;

/// <summary>Creates projects by the engine's command <c>straylight new</c> (<c>Source/Tools/Project</c>).</summary>
public sealed class TemplateProjectCreator : IProjectCreator
{
    public string Create(string name, string folder)
    {
        string command = Path.Combine(DotnetCli.Engine, "Source", "Tools", "Project");
        DotnetCli.Run("run", "--project", command, "--", "new", name, "--folder", folder);
        return Path.Combine(folder, name, "Source", "Game", ProjectFile.Folder, name + ProjectFile.Extension);
    }
}
