using System;
using System.IO;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Scenes;

/// <summary>Reads <c>.slscene</c> files for the Resource Manager; scenes are written by <see cref="SceneManager.Save"/>.</summary>
internal sealed class SceneFileLoader : IResourceLoader<SceneFile>
{
    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public SceneFile Load(Stream file, string path)
    {
        byte[] bytes = BuiltReader.ReadAll(file);
        ReadOnlyMemory<byte> text = SceneText.SkipMark(bytes);
        return SceneFile.Read(text, path);
    }

    public void Save(SceneFile resource, Stream file)
    {
        throw new NotSupportedException("Scenes are written by the scene manager.");
    }
}
