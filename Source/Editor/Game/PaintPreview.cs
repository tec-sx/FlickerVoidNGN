using System;
using System.Numerics;

using Straylight.Editor.Core.Scenes;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Coats;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Graphics.Volumes;

using EditorCamera = Straylight.Editor.Core.Cameras.EditorCamera;
using StraylightGame = Straylight.Framework.Game;

namespace Straylight.Editor.Game;

/// <summary>
/// Draws a tile's picture of a material as the Paint mode lays it, with the edited game's own renderer: a layer painted over a wall, a
/// stain as a dab on one, and a decal whole on what it lies on.
/// </summary>
public sealed class PaintPreview : IDisposable
{
    public const int TileWidth = 160;
    public const int TileHeight = 108;

    private const int Layer = RenderLayers.Count - 3;
    private const string Plaster = "Engine/Rendering/Materials/Plaster.slmat";
    private const float Aspect = (float)TileWidth / TileHeight;

    // Wider than any decal, and its middle higher than the damp at a wall's foot.
    private const float WallSize = 40;
    private const float WallDepth = 0.2f;

    // The metres of wall in a layer's picture from top to bottom, and how much more than a decal is in its own.
    private const float LayerHeight = 0.9f;
    private const float DecalMargin = 1.2f;
    private const float DecalDepth = 0.2f;

    // How long the brush lies on the wall: until it has laid all it can, and for a stain until there is that much in the dab's middle,
    // whose cells are small enough for a small picture.
    private const float WholeSeconds = 5;
    private const float DabSeconds = 0.2f;
    private const float DabCell = 0.025f;
    private const float DabRadius = 0.8f;

    // How bright the pictures are: less for a stain, which darkens a light wall.
    private const float Exposure = 1;
    private const float StainExposure = 0.65f;

    private static readonly Vector3 Middle = new Vector3(0, WallSize / 2, 0);

    private readonly PreviewStage _stage;
    private readonly LightingMood _mood = new LightingMood();
    private readonly EditorCamera _camera = new EditorCamera();
    private readonly SolidDescription _wall;
    private readonly Coat _whole = new Coat();
    private readonly Coat _dab = new Coat(DabCell, Vector3.One);

    public PaintPreview(EditorScene scene)
    {
        _stage = new PreviewStage(scene, Layer);
        _camera.FieldOfView = 24;
        _mood.SunDirection = Vector3.Normalize(new Vector3(0.6f, -0.6f, -0.7f));
        _mood.SunIntensity = 3;
        _mood.SunColor = new Vector3(1, 0.96f, 0.9f);
        _mood.MoonIntensity = 0;
        _mood.Ambient = 0.6f;
        _mood.AmbientOcclusion = 0;
        _mood.ContactShadowLength = 0;
        _mood.Tint = Vector3.One;
        _wall = SolidDescription.OfBox(new Vector3(WallSize, WallSize, WallDepth));
        _wall.Body = SolidBodyType.None;
        _wall.IsObstacle = false;
        SolidTriangles triangles = new SolidTriangles();
        triangles.Write(_wall.Shape);
        CoatBrush brush = new CoatBrush();
        Dab(brush, _whole, triangles, 0, 2 * LayerHeight, 0, WholeSeconds);
        Dab(brush, _dab, triangles, LayerHeight / 2, DabRadius, 1, DabSeconds);
    }

    /// <summary>A wall of plaster with a layer of the material's file on it; null for one that can't be read, and where the game draws nothing.</summary>
    public TilePicture? DrawLayer(string path)
    {
        EditorView? editor;
        Material? material = Begin(path, out editor);
        if (material is null)
        {
            return null;
        }

        StraylightGame game = editor!.Game;
        Entity wall = BuildWall(game, Plaster);
        float stain = game.Engine.Graphics!.Materials.GetNumber(material, "stain");
        bool isStain = stain > 0.5f;
        Coat coat = isStain ? _dab : _whole;
        _mood.Exposure = isStain ? StainExposure : Exposure;
        CoatDescription description = new CoatDescription(coat, string.Empty, new Material?[] { material });
        game.Graphics!.Coats.Add(wall, in description);
        game.Graphics.SetLayer(wall, Layer);
        TilePicture? picture = Draw(LayerHeight);
        game.Entities.Destroy(wall);
        return picture;
    }

    /// <summary>A decal of the material's file, so many metres wide, on a wall of another's; null for one that can't be read, and where the game draws nothing.</summary>
    public TilePicture? DrawDecal(string path, string under, float width)
    {
        EditorView? editor;
        Material? material = Begin(path, out editor);
        if (material is null)
        {
            return null;
        }

        StraylightGame game = editor!.Game;
        Entity wall = BuildWall(game, under);
        game.Graphics!.SetLayer(wall, Layer);
        float height = FindHeight(game, material, width);
        Entity decal = game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = Middle;
        game.Transforms.Add(decal, in place, Entity.None);
        DecalDescription description = new DecalDescription(material, new Vector3(width, height, DecalDepth));
        game.Graphics.Decals.Add(decal, in description);
        game.Graphics.SetLayer(decal, Layer);
        _mood.Exposure = Exposure;
        TilePicture? picture = Draw(MathF.Max(height, width / Aspect) * DecalMargin);
        game.Entities.Destroy(decal);
        game.Entities.Destroy(wall);
        return picture;
    }

    /// <summary>How high a decal of a material is that is so many metres wide: as its picture is, a square without one.</summary>
    public static float FindHeight(StraylightGame game, Material material, float width)
    {
        Texture? texture = game.Engine.Graphics!.Materials.GetTexture(material, "texture");
        return texture is null ? width : width * texture.Height / texture.Width;
    }

    public void Dispose()
    {
        _stage.Dispose();
        _whole.Dispose();
        _dab.Dispose();
    }

    private Material? Begin(string path, out EditorView? editor)
    {
        bool isNew;
        editor = _stage.Begin(out isNew);
        if (editor is null)
        {
            return null;
        }

        Material? material;
        string? problem;
        editor.Game.Engine.Resources.TryLoad(path, out material, out problem);
        return material;
    }

    // Its front lies at z 0.
    private Entity BuildWall(StraylightGame game, string material)
    {
        Entity wall = game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = new Vector3(0, 0, -WallDepth / 2);
        game.Transforms.Add(wall, in place, Entity.None);
        SolidDescription description = _wall;
        Material? found;
        string? problem;
        bool isThere = game.Engine.Resources.TryLoad(material, out found, out problem);
        description.Material = isThere ? material : Plaster;
        game.Solids.Add(wall, in description);
        return wall;
    }

    // What a picture so many metres high shows of the wall's middle, seen straight on.
    private TilePicture? Draw(float height)
    {
        float half = float.DegreesToRadians(_camera.FieldOfView) / 2;
        float distance = height / 2 / MathF.Tan(half);
        _camera.LookAt(Middle, 0, 0, distance);
        CameraSetup camera = _camera.ToSetup();
        byte[]? pixels = _stage.Render(_mood, camera, TileWidth, TileHeight, TimeSpan.FromSeconds(1.0 / 60));
        if (pixels is null)
        {
            return null;
        }

        for (int alpha = 3; alpha < pixels.Length; alpha += 4)
        {
            pixels[alpha] = 255;
        }

        return new TilePicture(pixels, TileWidth, TileHeight);
    }

    // One touch of the brush on the wall's front, so many metres over its middle.
    private static void Dab(CoatBrush brush, Coat coat, SolidTriangles wall, float up, float radius, float falloff, float seconds)
    {
        CoatSurface surface = new CoatSurface();
        ReadOnlySpan<Vector3> positions = new ReadOnlySpan<Vector3>(wall.Positions, 0, wall.VertexCount);
        ReadOnlySpan<uint> indices = new ReadOnlySpan<uint>(wall.Indices, 0, wall.IndexCount);
        Matrix4x4 toCells = coat.GetWorldToCells(Matrix4x4.Identity);
        surface.Add(positions, wall.Attributes, indices, in toCells);
        CoatStamp stamp = new CoatStamp();
        stamp.Centre = coat.ToCells(new Vector3(0, (WallSize / 2) + up, WallDepth / 2));
        stamp.Normal = Vector3.UnitZ;
        stamp.Radius = radius / coat.Cell;
        stamp.Strength = 1;
        stamp.Falloff = falloff;
        stamp.Seconds = seconds;
        brush.Paint(coat, surface, in stamp, 1);
    }
}
