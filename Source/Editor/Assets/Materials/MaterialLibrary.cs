using System;
using System.Collections.Generic;
using System.IO;

using Straylight.Engine.Graphics.Materials;

namespace Straylight.Editor.Assets.Materials;

/// <summary>
/// Where the material editor reads materials and masters: the project's content first, unsaved edits included, then the game's built
/// content, which holds the engine's own masters and materials (<c>Engine/Rendering/...</c>) and the scene shader's parameters.
/// </summary>
public sealed class MaterialLibrary
{
    /// <summary>The scene shader's parameters, which every material sets before its master's own.</summary>
    public const string SceneParametersPath = "Engine/Rendering/Scene.slparams";

    /// <summary>The built content's folder of the engine's own files.</summary>
    public const string EngineFolder = "Engine";

    private readonly IContentManager _content;
    private readonly string? _builtContent;

    /// <summary>Without built content, only the project's files are read.</summary>
    public MaterialLibrary(IContentManager content, string? builtContent)
    {
        _content = content;
        _builtContent = builtContent;
    }

    public IContentManager Content
    {
        get { return _content; }
    }

    public string? BuiltContent
    {
        get { return _builtContent; }
    }

    public MaterialFile ReadMaterial(string path)
    {
        byte[] contents = Read(path);
        return MaterialFiles.ReadMaterial(contents, path);
    }

    public MasterFile ReadMaster(string path)
    {
        byte[] contents = Read(path);
        return MaterialFiles.ReadMaster(contents, path);
    }

    /// <summary>The scene shader's parameters, or none when the built content lacks them.</summary>
    public List<ShaderParameter> ReadSceneParameters()
    {
        if (!Exists(SceneParametersPath))
        {
            return new List<ShaderParameter>();
        }

        byte[] contents = Read(SceneParametersPath);
        return MaterialFiles.ReadParameters(contents, SceneParametersPath);
    }

    /// <summary>Whether the file is the project's, so it can be edited, rather than the engine's or an extension's, which are only read.</summary>
    public bool IsProjectFile(string path)
    {
        if (IsEngineFile(path))
        {
            return false;
        }

        string fullPath = _content.GetFullPath(path);
        return File.Exists(fullPath);
    }

    public static bool IsEngineFile(string path)
    {
        return path.StartsWith(EngineFolder + "/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("Extensions/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("Kits/", StringComparison.OrdinalIgnoreCase);
    }

    public bool Exists(string path)
    {
        string fullPath = _content.GetFullPath(path);
        if (File.Exists(fullPath))
        {
            return true;
        }

        string? built = GetBuiltPath(path);
        return built != null && File.Exists(built);
    }

    /// <summary>The file's contents, the project's held edits included; throws <see cref="IOException"/> when neither has it.</summary>
    public byte[] Read(string path)
    {
        string inContent = _content.GetFullPath(path);
        if (File.Exists(inContent))
        {
            UnsavedContent? unsaved = _content as UnsavedContent;
            if (unsaved != null)
            {
                return unsaved.Read(path);
            }

            string fullPath = _content.GetFullPath(path);
            return File.ReadAllBytes(fullPath);
        }

        string? built = GetBuiltPath(path);
        if (built == null || !File.Exists(built))
        {
            throw new FileNotFoundException(path + " is in neither the content folder nor the built content.", path);
        }

        return File.ReadAllBytes(built);
    }

    /// <summary>The engine's files in the built content with the extension, by path with forward slashes; the content may list them too.</summary>
    public List<string> FindBuilt(string extension)
    {
        List<string> found = new List<string>();
        if (_builtContent == null)
        {
            return found;
        }

        string engine = Path.Combine(_builtContent, EngineFolder);
        if (!Directory.Exists(engine))
        {
            return found;
        }

        foreach (string fullPath in Directory.EnumerateFiles(engine, "*" + extension, SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(_builtContent, fullPath);
            string path = relative.Replace(Path.DirectorySeparatorChar, '/');
            found.Add(path);
        }

        return found;
    }

    private string? GetBuiltPath(string path)
    {
        if (_builtContent == null)
        {
            return null;
        }

        return Path.Combine(_builtContent, path);
    }
}
