using System;
using System.Collections.Generic;
using System.Reflection;

namespace Straylight.Framework.Interface.UI.Views;

/// <summary>
/// Where views come from: XAML by path from the assemblies added, the newest first, with the theme as their shared resources. An
/// assembly embeds its folder of views, fonts and pictures by path
/// (<c>&lt;EmbeddedResource Include="Views/**" LogicalName="%(RecursiveDir)%(Filename)%(Extension)" /&gt;</c>, read as
/// <c>Hud/Notes.xaml</c>), so they ship inside it, NativeAOT builds included. Given the folder its XAML is written in, which a
/// development build names (<see cref="FindSourceFolder"/>), it reads the files there first and remakes a view in place, with its
/// view model, as its file is saved.
/// </summary>
public sealed class ViewLibrary
{
    /// <summary>
    /// The key of the assembly metadata naming the folder its XAML is written in, which a development build sets
    /// (<c>&lt;AssemblyMetadata Include="XamlSourceFolder" Value="$(MSBuildProjectDirectory)" /&gt;</c>) and a release build leaves out.
    /// </summary>
    public const string SourceFolderKey = "XamlSourceFolder";

    private readonly List<Assembly> _sources = new List<Assembly>();
    private string? _theme;
    private int _loaded;

    internal ViewLibrary()
    {
    }

    /// <summary>Views loaded or parsed.</summary>
    public int Loaded
    {
        get
        {
            return _loaded;
        }
    }

    /// <summary>The theme's path, or null before one is set.</summary>
    public string? Theme
    {
        get
        {
            return _theme;
        }
    }

    /// <summary>The folder an assembly's metadata names as the one its XAML is written in, or null, as in a release build.</summary>
    public static string? FindSourceFolder(Assembly assembly)
    {
        object[] attributes = assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), false);
        for (int i = 0; i < attributes.Length; i++)
        {
            AssemblyMetadataAttribute metadata = (AssemblyMetadataAttribute)attributes[i];
            if (metadata.Key == SourceFolderKey)
            {
                return metadata.Value;
            }
        }

        return null;
    }

    /// <summary>Adds the assembly's views, fonts and pictures, its XAML read from the folder first when one is given and is there.</summary>
    public void AddSource(Assembly assembly, string? sourceFolder)
    {
        ViewSources.Add(assembly, sourceFolder);
        if (_sources.IndexOf(assembly) < 0)
        {
            _sources.Add(assembly);
        }
    }

    public void RemoveSource(Assembly assembly)
    {
        ViewSources.Remove(assembly);
        _sources.Remove(assembly);
    }

    /// <summary>The resource dictionary every view reads its styles, brushes and templates from.</summary>
    public void SetTheme(string path)
    {
        Noesis.GUI.LoadApplicationResources(path);
        _theme = path;
    }

    /// <summary>The view of the XAML at the path, bound to the view model; throws when no source holds it or its root is no element.</summary>
    public View Load(string path, object viewModel)
    {
        object loaded = Noesis.GUI.LoadXaml(path);
        Noesis.FrameworkElement? root = loaded as Noesis.FrameworkElement;
        if (root is null)
        {
            throw new InvalidOperationException(path + " holds no element to show.");
        }

        _loaded++;
        return new View(path, root, viewModel);
    }

    /// <summary>A view of XAML given as text, for views made in code and tests.</summary>
    public View Parse(string xaml, object viewModel)
    {
        object parsed = Noesis.GUI.ParseXaml(xaml);
        Noesis.FrameworkElement? root = parsed as Noesis.FrameworkElement;
        if (root is null)
        {
            throw new InvalidOperationException("The XAML holds no element to show.");
        }

        _loaded++;
        return new View("(text)", root, viewModel);
    }

    /// <summary>Takes away the sources this library added, as its interface goes.</summary>
    internal void RemoveSources()
    {
        for (int i = 0; i < _sources.Count; i++)
        {
            ViewSources.Remove(_sources[i]);
        }

        _sources.Clear();
    }
}
