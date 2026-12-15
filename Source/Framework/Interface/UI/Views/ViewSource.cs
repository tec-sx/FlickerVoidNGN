using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Interface.UI.Views;

/// <summary>
/// One assembly's embedded files by their path with forward slashes (MSBuild names them with the build machine's separator), and
/// the folder its XAML is written in when one is given and is there, watched for files saved.
/// </summary>
internal sealed class ViewSource : IDisposable
{
    public readonly Assembly Assembly;
    public readonly string AssemblyName;

    /// <summary>The XAML's folder on disk, or null.</summary>
    public readonly FolderSource? Folder;

    private readonly Dictionary<string, string> _names;

    public ViewSource(Assembly assembly, string? sourceFolder)
    {
        Assembly = assembly;
        string? name = assembly.GetName().Name;
        AssemblyName = "an assembly";
        if (name is not null)
        {
            AssemblyName = name;
        }

        _names = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] resources = assembly.GetManifestResourceNames();
        for (int i = 0; i < resources.Length; i++)
        {
            string resource = resources[i];
            _names[resource.Replace('\\', '/')] = resource;
        }

        if (sourceFolder is not null && Directory.Exists(sourceFolder))
        {
            Folder = new FolderSource(sourceFolder, true);
        }
    }

    public Dictionary<string, string>.KeyCollection Names
    {
        get
        {
            return _names.Keys;
        }
    }

    /// <summary>The embedded file of the path, or null when there is none.</summary>
    public Stream? OpenResource(string path)
    {
        string? resource;
        if (!_names.TryGetValue(path, out resource))
        {
            return null;
        }

        return Assembly.GetManifestResourceStream(resource);
    }

    /// <summary>
    /// The folder's file of the path, read whole so that an editor saving it again is never kept from it, or null when the folder has
    /// no such file or it can't be read.
    /// </summary>
    public Stream? OpenSource(string path)
    {
        if (Folder is null || !Folder.Exists(path))
        {
            return null;
        }

        try
        {
            string full = Path.Combine(Folder.Root, path);
            byte[] bytes = File.ReadAllBytes(full);
            return new MemoryStream(bytes, false);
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

    public void Dispose()
    {
        if (Folder is not null)
        {
            Folder.Dispose();
        }
    }
}
