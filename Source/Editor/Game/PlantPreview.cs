using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Editor.Core.Scenes;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Framework.Graphics.Views;

using EditorCamera = Straylight.Editor.Core.Cameras.EditorCamera;

namespace Straylight.Editor.Game;

/// <summary>Draws pictures of plants alone, in the day's light, with the edited game's own renderer: a still one of a file for a tile, or one being made, in any wind and season.</summary>
public sealed class PlantPreview : IDisposable
{
    private const int Layer = RenderLayers.Count - 2;
    private const int TileWidth = 128;
    private const int TileHeight = 96;
    private const float DaySun = 3;

    // How much more than the plant the picture holds, for the leaves the wind moves out.
    private const float Margin = 1.14f;

    private readonly PreviewStage _stage;
    private readonly LightingMood _mood = new LightingMood();
    private readonly EditorCamera _camera = new EditorCamera();
    private PlantStand? _stand;
    private Plant? _own;
    private string _ownText = string.Empty;

    public PlantPreview(EditorScene scene)
    {
        _stage = new PreviewStage(scene, Layer);
        _camera.FieldOfView = 24;
        _mood.SunDirection = Vector3.Normalize(new Vector3(0.6f, -0.7f, -0.6f));
        _mood.SunIntensity = DaySun;
        _mood.SunColor = new Vector3(1, 0.96f, 0.9f);
        _mood.MoonIntensity = 0;
        _mood.Ambient = 0.6f;
        _mood.AmbientOcclusion = 0;
        _mood.ContactShadowLength = 0;
        _mood.Exposure = 1;
        _mood.Tint = Vector3.One;
    }

    /// <summary>A tile's picture of a plant's file as summer has it; null where the game draws nothing.</summary>
    public PlantPicture? DrawFile(string path)
    {
        FoliageExtension? extension = Begin();
        if (extension is null)
        {
            return null;
        }

        Plant plant = extension.Library.Find(path);
        _mood.Wind = 0;
        _mood.LeafTurn = 0;
        _mood.LeafFall = 0;
        return Draw(plant, 0.5f, TileWidth, TileHeight, 1f / 60);
    }

    /// <summary>A tile's picture of what a file's text grows.</summary>
    public PlantPicture? DrawTile(string text)
    {
        return DrawTile(text, TileWidth, TileHeight);
    }

    /// <summary>As <see cref="DrawTile(string)"/>, so many pixels wide and high.</summary>
    public PlantPicture? DrawTile(string text, int width, int height)
    {
        List<string> problems = new List<string>();
        return DrawText(text, problems, 0.5f, 0, 0, 0, width, height);
    }

    /// <summary>
    /// Draws the plant of a file's text so large, turned by radians, in a wind of metres a second and with so much of its leaves turned
    /// and fallen; it is grown when the text is another than the last, and what is wrong in it told then.
    /// </summary>
    public PlantPicture? DrawText(string text, List<string> problems, float turn, float wind, float leafTurn, float leafFall, int width, int height)
    {
        FoliageExtension? extension = Begin();
        if (extension is null)
        {
            return null;
        }

        if (_own is null || text != _ownText)
        {
            problems.Clear();
            Plant grown = extension.Library.Grow("New plant", text, problems);
            _own?.Dispose();
            _own = grown;
            _ownText = text;
        }

        _mood.Wind = wind;
        _mood.LeafTurn = leafTurn;
        _mood.LeafFall = leafFall;
        return Draw(_own, turn, width, height, 1f / 30);
    }

    /// <summary>Takes the plant shown away, and the view it was drawn in.</summary>
    public void Dispose()
    {
        _stand?.Dispose();
        _own?.Dispose();
        _stand = null;
        _own = null;
        _stage.Dispose();
    }

    private FoliageExtension? Begin()
    {
        bool isNew;
        EditorView? editor = _stage.Begin(out isNew);
        if (editor is null)
        {
            return null;
        }

        if (isNew)
        {
            // What stood in another game went with it.
            _stand = new PlantStand(editor.Game.Graphics!, Layer);
            _own = null;
        }

        FoliageExtension? extension;
        editor.Game.Modules.TryGet(out extension);
        return extension;
    }

    private PlantPicture? Draw(Plant plant, float turn, int width, int height, float seconds)
    {
        _stand!.Show(plant, 0, turn, _mood.LeafFall);
        float aspect = (float)width / height;
        Bounds box = plant.Meshes[0].Box;
        float reach = MathF.Max(box.Extents.X, box.Extents.Z);
        float half = MathF.Max(box.Extents.Y, reach / aspect) * Margin;
        float distance = half / MathF.Tan(float.DegreesToRadians(_camera.FieldOfView) / 2);
        _camera.LookAt(new Vector3(0, box.Center.Y, 0), 0, -0.18f, distance + (reach / 2));
        CameraSetup camera = _camera.ToSetup();
        byte[]? pixels = _stage.Render(_mood, camera, width, height, TimeSpan.FromSeconds(seconds));
        _stand.Dispose();
        if (pixels is null)
        {
            return null;
        }

        ClearBehind(pixels);
        return new PlantPicture(pixels, width, height);
    }

    // Nothing is drawn behind the plant, so what is wholly black there lets the panel's own backdrop through.
    private static void ClearBehind(byte[] pixels)
    {
        Span<byte> bytes = pixels;
        Span<uint> packed = MemoryMarshal.Cast<byte, uint>(bytes);
        for (int i = 0; i < packed.Length; i++)
        {
            uint color = packed[i] & 0x00ffffffu;
            if (color == 0)
            {
                packed[i] = 0;
            }
            else
            {
                packed[i] = color | 0xff000000u;
            }
        }
    }
}
