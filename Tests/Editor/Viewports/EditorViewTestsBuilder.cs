using System;
using System.Globalization;
using System.IO;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Services.Logging;
using Straylight.Editor.Scenes;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>An editor view of the test game, with a scene of one entity, drawn from the editor's camera looking at the middle.</summary>
public sealed class EditorViewTestsBuilder : IDisposable
{
    public const int Size = 32;

    public readonly OrbitCamera Camera = new OrbitCamera();

    private EditorView? _view;

    public EditorViewTestsBuilder()
    {
        Camera.Height = 6;
        Camera.Distance = 20;
    }

    public static string BoxAt(float x, float y, float z)
    {
        string position = x.ToString(CultureInfo.InvariantCulture) + ", " + y.ToString(CultureInfo.InvariantCulture) + ", " + z.ToString(CultureInfo.InvariantCulture);
        return "{ \"id\": \"0000000000000001\", \"name\": \"Box\", \"transform\": { \"position\": [" + position + "] }, \"meshLook\": { \"mesh\": \"" + TestGameSetup.BoxModel + "\" } }, "
            + "{ \"id\": \"0000000000000002\", \"name\": \"Lamp\", \"transform\": { \"position\": [3, 4, 3] }, \"pointLight\": { \"intensity\": 60, \"range\": 20 } }";
    }

    public EditorView Build()
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        TestGameSetup setup = new TestGameSetup();
        ILogOutput[] log = Array.Empty<ILogOutput>();
        try
        {
            _view = new EditorView(setup, content, Size, Size, log);
        }
        catch (GraphicsUnavailableException exception)
        {
            setup.Dispose();
            Assert.Skip(exception.Message);
            throw;
        }

        return _view;
    }

    public SceneDocument Scene(string entities)
    {
        return SceneDocument.Parse("Scenes/Test.slscene", "{ \"entities\": [ " + entities + " ] }");
    }

    public byte[] Render()
    {
        EditorView view = _view!;
        byte[] pixels = new byte[view.Width * view.Height * 4];
        view.Render(Camera, pixels);
        return pixels;
    }

    public bool RenderRan()
    {
        EditorView view = _view!;
        byte[] pixels = new byte[view.Width * view.Height * 4];
        return view.Render(Camera, pixels);
    }

    public uint Middle(byte[] pixels)
    {
        EditorView view = _view!;
        int index = ((view.Height / 2 * view.Width) + (view.Width / 2)) * 4;
        return BitConverter.ToUInt32(pixels, index);
    }

    public uint Corner(byte[] pixels)
    {
        return BitConverter.ToUInt32(pixels, 0);
    }

    public void Dispose()
    {
        if (_view is not null)
        {
            _view.Dispose();
        }
    }
}
