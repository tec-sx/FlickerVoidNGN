using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements;

/// <summary>
/// The views, styles, icons and fonts that ship inside assemblies. The assembly added last is asked first, so a game's file stands in
/// for one of the same path of the code it uses.
/// </summary>
public sealed class AssemblyViews : ViewFiles, IDisposable
{
    /// <summary>What a development build names the folder its files are written in by, among its assembly's metadata.</summary>
    public const string FolderKey = "ViewFolder";

    private readonly List<ViewAssembly> _assemblies = new List<ViewAssembly>();

    /// <summary>Adds an assembly's files, with those in the folder its development build names.</summary>
    public void Add(Assembly assembly)
    {
        string? folder = FindFolder(assembly);
        Add(assembly, folder);
    }

    /// <summary>Adds an assembly's files and those of a folder, which are read first.</summary>
    public void Add(Assembly assembly, string? folder)
    {
        ViewAssembly added = new ViewAssembly(assembly, folder);
        _assemblies.Add(added);
        Forget();
    }

    /// <summary>Adds the paths of the files saved since the last call.</summary>
    public void CollectSaved(List<string> saved)
    {
        for (int i = 0; i < _assemblies.Count; i++)
        {
            _assemblies[i].CollectSaved(saved);
        }
    }

    /// <summary>Where a file is written, on the disk of a development build; null for one that is only inside its assembly.</summary>
    public string? FindSource(string path)
    {
        for (int i = _assemblies.Count - 1; i >= 0; i--)
        {
            string? full = _assemblies[i].FindSource(path);
            if (full != null)
            {
                return full;
            }
        }

        return null;
    }

    public override string? ReadText(string path)
    {
        byte[]? file = ReadBytes(path);
        if (file == null)
        {
            return null;
        }

        ReadOnlySpan<byte> text = file;
        if (text.StartsWith(Encoding.UTF8.Preamble))
        {
            text = text.Slice(Encoding.UTF8.Preamble.Length);
        }

        return Encoding.UTF8.GetString(text);
    }

    public override byte[]? ReadBytes(string path)
    {
        for (int i = _assemblies.Count - 1; i >= 0; i--)
        {
            byte[]? file = _assemblies[i].Read(path);
            if (file != null)
            {
                return file;
            }
        }

        return null;
    }

    public void Dispose()
    {
        for (int i = 0; i < _assemblies.Count; i++)
        {
            _assemblies[i].Dispose();
        }

        _assemblies.Clear();
    }

    protected override void List(List<string> paths)
    {
        for (int i = 0; i < _assemblies.Count; i++)
        {
            _assemblies[i].List(paths);
        }
    }

    private static string? FindFolder(Assembly assembly)
    {
        foreach (AssemblyMetadataAttribute metadata in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
        {
            if (metadata.Key == FolderKey)
            {
                return metadata.Value;
            }
        }

        return null;
    }
}
