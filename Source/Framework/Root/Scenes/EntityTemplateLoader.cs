using System;
using System.IO;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Scenes;

/// <summary>Reads <c>.slentity</c> files for the Resource Manager.</summary>
internal sealed class EntityTemplateLoader : IResourceLoader<EntityTemplate>
{
    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public EntityTemplate Load(Stream file, string path)
    {
        byte[] bytes = BuiltReader.ReadAll(file);
        ReadOnlyMemory<byte> text = SceneText.SkipMark(bytes);
        return EntityTemplate.Read(text, path);
    }

    public void Save(EntityTemplate resource, Stream file)
    {
        throw new NotSupportedException("Templates are written by the scene manager.");
    }
}
