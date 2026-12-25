using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Elements;

/// <summary>
/// The files one assembly holds, by their paths with forward slashes, and in a development build the folder they were built from, read
/// first and watched for files saved.
/// </summary>
internal sealed class ViewAssembly : IDisposable
{
    public readonly Assembly Assembly;

    private readonly Dictionary<string, string> _resources = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly FolderSource? _folder;

    public ViewAssembly(Assembly assembly, string? folder)
    {
        Assembly = assembly;
        string[] resources = assembly.GetManifestResourceNames();
        for (int i = 0; i < resources.Length; i++)
        {
            // The build names them with the separator of the machine it ran on.
            string path = resources[i].Replace('\\', '/');
            _resources[path] = resources[i];
        }

        if (folder != null && Directory.Exists(folder))
        {
            _folder = new FolderSource(folder, true);
        }
    }

    public void List(List<string> paths)
    {
        foreach (string path in _resources.Keys)
        {
            paths.Add(path);
        }

        if (_folder != null)
        {
            _folder.List(string.Empty, "*", paths);
        }
    }

    public void CollectSaved(List<string> saved)
    {
        if (_folder != null)
        {
            _folder.CollectChanges(saved);
        }
    }

    public string? FindSource(string path)
    {
        if (_folder == null || !_folder.Exists(path))
        {
            return null;
        }

        return Path.GetFullPath(path, _folder.Root);
    }

    /// <summary>The whole of a file, or null when there is none.</summary>
    public byte[]? Read(string path)
    {
        byte[]? file = ReadFromFolder(path);
        if (file != null)
        {
            return file;
        }

        string? resource;
        if (!_resources.TryGetValue(path, out resource))
        {
            return null;
        }

        using Stream stream = Assembly.GetManifestResourceStream(resource)!;
        file = new byte[stream.Length];
        stream.ReadExactly(file);
        return file;
    }

    public void Dispose()
    {
        if (_folder != null)
        {
            _folder.Dispose();
        }
    }

    // Null as well while another program writes it; it is told of once more when that is done.
    private byte[]? ReadFromFolder(string path)
    {
        if (_folder == null || !_folder.Exists(path))
        {
            return null;
        }

        try
        {
            string full = Path.Combine(_folder.Root, path);
            return File.ReadAllBytes(full);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
