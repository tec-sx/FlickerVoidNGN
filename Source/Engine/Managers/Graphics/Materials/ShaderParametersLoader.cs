using System;
using System.IO;
using System.Text.Json;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>Loads the <c>.slparams</c> files the content build writes beside a shader.</summary>
internal sealed class ShaderParametersLoader : IResourceLoader<ShaderParameters>
{
    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public ShaderParameters Load(Stream file, string path)
    {
        JsonDocument document = MaterialJson.Parse(file, path);
        try
        {
            return MaterialJson.ReadShaderParameters(document.RootElement, path);
        }
        finally
        {
            document.Dispose();
        }
    }

    public void Save(ShaderParameters resource, Stream file)
    {
        throw new NotSupportedException("Shader parameters are written by the content build.");
    }
}
