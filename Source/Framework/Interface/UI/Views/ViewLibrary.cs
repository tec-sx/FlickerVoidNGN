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
    private readonly List<string> _added = new List<string>();
    private readonly List<View> _views = new List<View>();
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
        bool newUse = _sources.IndexOf(assembly) < 0;
        ViewSources.Add(assembly, sourceFolder, newUse);
        if (newUse)
        {
            _sources.Add(assembly);
        }
    }

    public void RemoveSource(Assembly assembly)
    {
        if (_sources.Remove(assembly))
        {
            ViewSources.Remove(assembly);
        }
    }

    /// <summary>The resource dictionary every view reads its styles, brushes and templates from.</summary>
    public void SetTheme(string path)
    {
        Noesis.GUI.LoadApplicationResources(path);
        _theme = path;
        for (int i = 0; i < _added.Count; i++)
        {
            Merge(_added[i]);
        }
    }

    /// <summary>
    /// Adds a resource dictionary over the theme, such as a game's templates for its own view models, which every view then finds;
    /// kept over a later theme too. Throws when no source holds it or it holds no dictionary.
    /// </summary>
    public void AddResources(string path)
    {
        if (_added.IndexOf(path) >= 0)
        {
            return;
        }

        _added.Add(path);
        if (_theme is not null)
        {
            Merge(path);
        }
    }

    private static void Merge(string path)
    {
        object loaded = Noesis.GUI.LoadXaml(path);
        Noesis.ResourceDictionary? added = loaded as Noesis.ResourceDictionary;
        if (added is null)
        {
            throw new InvalidOperationException(path + " holds no resource dictionary.");
        }

        Noesis.ResourceDictionary resources = Noesis.GUI.GetApplicationResources();
        resources.MergedDictionaries.Add(added);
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

        return Keep(path, root, viewModel);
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

        return Keep("(text)", root, viewModel);
    }

    private View Keep(string path, Noesis.FrameworkElement root, object viewModel)
    {
        View view = new View(path, root, viewModel, this);
        _views.Add(view);
        _loaded++;
        return view;
    }

    /// <summary>Lets every view not disposed read its bindings again, those in no layer now too.</summary>
    internal void Rebind()
    {
        for (int i = 0; i < _views.Count; i++)
        {
            _views[i].Rebind();
        }
    }

    internal void Forget(View view)
    {
        _views.Remove(view);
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
