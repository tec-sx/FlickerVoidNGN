using System;
using System.Globalization;
using System.IO;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Game;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Services.Logging;

namespace Straylight.Editor.Tests.Game;

/// <summary>An editor view of the test game, drawn from the editor's camera looking at the middle from 20 m; skips without a GPU.</summary>
public sealed class EditorViewTestsBuilder : IDisposable
{
    public const int Size = 32;

    public const string ScenePath = "Scenes/Test.slscene";

    public const string BoxId = "0000000000000001";

    /// <summary>How many frames a change of mood is given to settle in the picture's frame-to-frame history.</summary>
    private const int SettleFrames = 8;

    public readonly EditorCamera Camera = new EditorCamera();

    private EditorView? _view;

    public EditorViewTestsBuilder()
    {
        Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 20);
    }

    /// <summary>A box of 2 m a side at the place, and a lamp above it.</summary>
    public static string BoxAt(float x, float y, float z)
    {
        string box = BoxOnlyAt(x, y, z);
        return box + ", { \"id\": \"0000000000000002\", \"name\": \"Lamp\", \"transform\": { \"position\": [3, 4, 3] }, \"pointLight\": { \"intensity\": 60, \"range\": 20 } }";
    }

    /// <summary>A box of 2 m a side at the place, with nothing else.</summary>
    public static string BoxOnlyAt(float x, float y, float z)
    {
        string position = x.ToString(CultureInfo.InvariantCulture) + ", " + y.ToString(CultureInfo.InvariantCulture) + ", " + z.ToString(CultureInfo.InvariantCulture);
        return "{ \"id\": \"" + BoxId + "\", \"name\": \"Box\", \"transform\": { \"position\": [" + position + "] }, \"meshLook\": { \"mesh\": \"" + TestGameSetup.BoxModel + "\" } }";
    }

    public static string Scene(string entities)
    {
        return "{ \"entities\": [ " + entities + " ] }";
    }

    public static SceneDocument Document(string entities)
    {
        string text = Scene(entities);
        return SceneDocument.Parse(ScenePath, text);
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

    /// <summary>Disposes the view and makes the game anew from a new setup, as Stop does after Play.</summary>
    public EditorView Rebuild()
    {
        _view!.Dispose();
        _view = null;
        return Build();
    }

    public void Show(string entities)
    {
        string text = Scene(entities);
        _view!.Show(ScenePath, text);
    }

    public byte[] Render()
    {
        EditorView view = _view!;
        byte[] pixels = new byte[view.Width * view.Height * 4];
        view.Render(Camera, pixels);
        return pixels;
    }

    /// <summary>
    /// Renders frames until what is kept from frame to frame has followed a change, and gives the brightest of the top left corner's
    /// red, green and blue, where the sky shows.
    /// </summary>
    public int RenderCornerBrightness()
    {
        byte[] pixels = Render();
        for (int frame = 0; frame < SettleFrames; frame++)
        {
            pixels = Render();
        }

        uint corner = Corner(pixels);
        int red = (int)(corner & 0xFF);
        int green = (int)((corner >> 8) & 0xFF);
        int blue = (int)((corner >> 16) & 0xFF);
        int most = Math.Max(green, blue);
        return Math.Max(red, most);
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

    public uint At(byte[] pixels, int x, int y)
    {
        EditorView view = _view!;
        int index = ((y * view.Width) + x) * 4;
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
