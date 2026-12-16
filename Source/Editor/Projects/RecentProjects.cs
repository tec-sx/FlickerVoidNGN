using System;
using System.Collections.Generic;
using System.IO;

namespace Straylight.Editor.Projects;

/// <summary>The project files the editor opened, newest first, kept one path a line in a file of the user's.</summary>
public sealed class RecentProjects
{
    public const int MostKept = 10;

    private readonly string _file;
    private readonly List<string> _paths = new List<string>();

    public RecentProjects(string file)
    {
        _file = file;
        if (!File.Exists(file))
        {
            return;
        }

        string[] lines = File.ReadAllLines(file);
        for (int index = 0; index < lines.Length && _paths.Count < MostKept; index++)
        {
            string line = lines[index].Trim();
            if (line.Length > 0 && !_paths.Contains(line))
            {
                _paths.Add(line);
            }
        }
    }

    /// <summary>The file in the user's application data where the editor keeps the list.</summary>
    public static string DefaultFile
    {
        get
        {
            string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(data, "Straylight", "Editor", "RecentProjects.txt");
        }
    }

    public IReadOnlyList<string> Paths
    {
        get { return _paths; }
    }

    /// <summary>Puts the project first and writes the list.</summary>
    public void Add(string path)
    {
        string fullPath = Path.GetFullPath(path);
        _paths.Remove(fullPath);
        _paths.Insert(0, fullPath);
        if (_paths.Count > MostKept)
        {
            _paths.RemoveAt(_paths.Count - 1);
        }

        Save();
    }

    /// <summary>Takes a project off the list, such as one whose file is gone, and writes the list.</summary>
    public void Remove(string path)
    {
        if (_paths.Remove(path))
        {
            Save();
        }
    }

    private void Save()
    {
        string? folder = Path.GetDirectoryName(_file);
        if (folder is not null && folder.Length > 0)
        {
            Directory.CreateDirectory(folder);
        }

        File.WriteAllLines(_file, _paths);
    }
}
