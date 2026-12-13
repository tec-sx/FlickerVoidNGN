using System;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Pipelines;

/// <summary>
/// The compiled shaders of one folder, <c>Name.EntryPoint.spv</c> files the content build writes, read through the Resource Manager
/// when a pass is made.
/// </summary>
public sealed class ShaderLibrary
{
    /// <summary>Where the content build puts the engine's own shaders.</summary>
    public const string EngineFolder = "Engine/Rendering";

    public readonly string Folder;

    private readonly ResourceManager _resources;

    public ShaderLibrary(ResourceManager resources, string folder)
    {
        _resources = resources;
        Folder = folder;
    }

    /// <summary>The code of one entry point of a shader; throws a <see cref="ResourceException"/> naming the file when it was not built.</summary>
    public ShaderBytecode Load(string shader, string entryPoint)
    {
        string path = GetPath(shader, entryPoint);
        if (!_resources.Exists(path))
        {
            throw new ResourceException(path, path + " doesn't exist. Shaders are compiled by the content build (FlickerVoidContent).", null);
        }

        byte[] code = _resources.ReadBytes(path);
        return new ShaderBytecode(code, entryPoint);
    }

    /// <summary>Whether the shader's entry point was built.</summary>
    public bool Contains(string shader, string entryPoint)
    {
        string path = GetPath(shader, entryPoint);
        return _resources.Exists(path);
    }

    private string GetPath(string shader, string entryPoint)
    {
        string name = string.Concat(shader, ".", entryPoint, ".spv");
        return string.Concat(Folder, "/", name);
    }
}
