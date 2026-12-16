using System;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Editor.Materials;
using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Editor.Tests.Materials;

/// <summary>Builds the material preview in the test game of an empty project, skipping the test without a GPU.</summary>
internal sealed class MaterialPreviewTestsBuilder : IDisposable
{
    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();
    private MaterialPreview? _preview;

    public EditorScene Scene
    {
        get { return _scene.Scene; }
    }

    public MaterialPreview Build()
    {
        EditorScene scene = _scene.Scene;
        _preview = new MaterialPreview(scene);
        return _preview;
    }

    public static MaterialFile Material(string json)
    {
        byte[] contents = System.Text.Encoding.UTF8.GetBytes(json);
        return Straylight.Editor.Assets.Materials.MaterialFiles.ReadMaterial(contents, "Test.slmat");
    }

    /// <summary>The red, green and blue of the pixel at the column and row.</summary>
    public static byte[] PixelAt(byte[] pixels, int size, int x, int y)
    {
        int offset = ((y * size) + x) * 4;
        return new byte[] { pixels[offset], pixels[offset + 1], pixels[offset + 2] };
    }

    public void Dispose()
    {
        if (_preview is not null)
        {
            _preview.Dispose();
        }

        _scene.Dispose();
    }
}
