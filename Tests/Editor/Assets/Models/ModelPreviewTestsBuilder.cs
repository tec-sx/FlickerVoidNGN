using System;
using System.IO;

using Straylight.Editor.Assets.Models;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Editor.Materials;

namespace Straylight.Editor.Assets.Tests.Models;

/// <summary>
/// Builds the import popup's preview in the test game of an empty project, over a built ball written into a folder of its own in the
/// game's built content, as the content build would have made it; skips the test without a GPU.
/// </summary>
internal sealed class ModelPreviewTestsBuilder : IDisposable
{
    public const int Width = 96;
    public const int Height = 64;

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();
    private readonly string _built = Path.Combine(AppContext.BaseDirectory, "Content");
    private readonly string _folder = "Tests/ModelPreview/" + Path.GetFileNameWithoutExtension(Path.GetRandomFileName());
    private ModelPreview? _preview;

    /// <summary>The ball as the import names it, a <c>.glb</c> whose build is beside it.</summary>
    public string Ball
    {
        get { return _folder + "/Ball.glb"; }
    }

    public EditorScene Scene
    {
        get { return _scene.Scene; }
    }

    public ModelPreview Build()
    {
        EditorScene scene = _scene.Scene;
        IContentManager content = Substitute.For<IContentManager>();
        content.RootDirectory.Returns(_built);
        content.GetFullPath(Arg.Any<string>()).Returns(FindBuilt);
        string folder = Path.Combine(_built, _folder);
        Directory.CreateDirectory(folder);
        byte[] ball = PreviewMeshes.CreateSphere(0.5f, 16, 24);
        File.WriteAllBytes(Path.Combine(folder, "Ball.slmodel"), ball);
        _preview = new ModelPreview(scene, content);
        return _preview;
    }

    /// <summary>The red, green and blue of the pixel at the column and row.</summary>
    public static byte[] PixelAt(byte[] pixels, int x, int y)
    {
        int offset = ((y * Width) + x) * 4;
        return new byte[] { pixels[offset], pixels[offset + 1], pixels[offset + 2] };
    }

    public void Dispose()
    {
        if (_preview is not null)
        {
            _preview.Dispose();
        }

        _scene.Dispose();
        string folder = Path.Combine(_built, _folder);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }
    }

    private string FindBuilt(NSubstitute.Core.CallInfo call)
    {
        string path = call.ArgAt<string>(0);
        return Path.Combine(_built, path);
    }
}
