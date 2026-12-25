using System;
using System.IO;

using Straylight.Framework;
using Straylight.Tools.Builder.Formats;

namespace Straylight.Editor.Tests;

/// <summary>The files of a project that tests open: its C# project in Source/Game with the project file in its Config, and what a build of it leaves.</summary>
internal static class TestProject
{
    /// <summary>Writes a project into the folder and gives its project file.</summary>
    public static string Write(string folder, string name, string json = "{ }")
    {
        string game = Path.Combine(folder, "Source", "Game");
        string file = Path.Combine(game, ProjectFile.Folder, name + ProjectFile.Extension);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, json);
        File.WriteAllText(Path.Combine(game, name + ".Game.csproj"), "<Project />");
        return file;
    }

    /// <summary>
    /// Leaves what a build of the C# project does, a content folder that says it is built from the project's Content, the game's Config
    /// and a copied kit's own content, and gives the program.
    /// </summary>
    public static string Build(string game)
    {
        string folder = Path.GetDirectoryName(game)!;
        string built = Path.Combine(folder, "bin", "Content");
        Directory.CreateDirectory(built);
        string source = Path.GetFullPath(Path.Combine(folder, "..", "..", "Content"));
        string config = Path.Combine(folder, ProjectFile.Folder);
        string kit = Path.GetFullPath(Path.Combine(folder, "..", "Handling", "Content"));
        string[] manifest = new string[] { "folder=" + source + "|", "folder=" + config + "|" + ProjectFile.Folder, "folder=" + kit + "|Kits/Handling" };
        File.WriteAllLines(Path.Combine(built, ContentBuildManifest.FileName), manifest);
        return Path.Combine(folder, "bin", Path.GetFileNameWithoutExtension(game) + ".dll");
    }
}
