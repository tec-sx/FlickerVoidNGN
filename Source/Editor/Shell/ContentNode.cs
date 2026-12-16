using System;
using System.Collections.Generic;
using System.IO;

namespace Straylight.Editor.Shell;

/// <summary>A folder or file of the project's content in the content browser, its path as the game names it ('/' between folders).</summary>
public sealed class ContentNode
{
    public const string SceneExtension = ".slscene";

    public readonly string Name;
    public readonly string Path;
    public readonly bool IsFolder;

    private readonly List<ContentNode> _children = new List<ContentNode>();

    private ContentNode(string name, string path, bool isFolder)
    {
        Name = name;
        Path = path;
        IsFolder = isFolder;
    }

    public string Label
    {
        get { return Name; }
    }

    public List<ContentNode> Children
    {
        get { return _children; }
    }

    public bool IsScene
    {
        get { return !IsFolder && Path.EndsWith(SceneExtension, StringComparison.OrdinalIgnoreCase); }
    }

    /// <summary>The folders and files in a content folder, folders first, each by name; hidden ones (a leading dot) are left out.</summary>
    public static List<ContentNode> Build(string contentFolder)
    {
        List<ContentNode> nodes = new List<ContentNode>();
        if (Directory.Exists(contentFolder))
        {
            Fill(nodes, contentFolder, string.Empty);
        }

        return nodes;
    }

    private static void Fill(List<ContentNode> nodes, string folder, string prefix)
    {
        string[] folders = Directory.GetDirectories(folder);
        Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < folders.Length; index++)
        {
            string name = System.IO.Path.GetFileName(folders[index]);
            if (name.StartsWith('.'))
            {
                continue;
            }

            ContentNode node = new ContentNode(name, prefix + name, true);
            Fill(node._children, folders[index], prefix + name + "/");
            nodes.Add(node);
        }

        string[] files = Directory.GetFiles(folder);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < files.Length; index++)
        {
            string name = System.IO.Path.GetFileName(files[index]);
            if (name.StartsWith('.'))
            {
                continue;
            }

            nodes.Add(new ContentNode(name, prefix + name, false));
        }
    }
}
