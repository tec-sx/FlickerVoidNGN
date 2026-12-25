using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Viewports;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;

using SceneEntity = Straylight.Editor.Game.SceneEntity;
using StraylightGame = Straylight.Framework.Game;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>
/// The viewport in Paint before the wall of <see cref="ViewportViewModelPaintTestsBuilder"/> with the decal tool in hand, a poster of two
/// by three pixels and a stain without a picture to lay.
/// </summary>
internal sealed class ViewportViewModelDecalTestsBuilder : IDisposable
{
    public const string Poster = "Materials/Poster.slmat";
    public const string Stain = "Materials/Stain.slmat";
    public const string Broken = "Materials/Broken.slmat";

    private readonly ViewportViewModelPaintTestsBuilder _builder = new ViewportViewModelPaintTestsBuilder();

    public ViewportViewModel Viewport
    {
        get { return _builder.Viewport; }
    }

    public ViewportViewModelPaintTestsBuilder Paint
    {
        get { return _builder; }
    }

    public StraylightGame Game
    {
        get { return Viewport.Scene.Game; }
    }

    public DecalTool Tool
    {
        get { return (DecalTool)Viewport.Tools.Paint.Groups[1].Tools[0]; }
    }

    public DecalToolSettings Settings
    {
        get { return Tool.Settings; }
    }

    /// <summary>The scene with the wall and the entities, the tool in hand with the poster.</summary>
    public ViewportViewModel Build(string entities = "")
    {
        string all = ViewportViewModelPaintTestsBuilder.Wall;
        if (entities.Length > 0)
        {
            all = all + ", " + entities;
        }

        ViewportViewModel viewport = _builder.Build(all);
        AddMaterials();
        viewport.TakeTool(ViewportModeType.Paint, Tool);
        Settings.Material = Poster;
        _builder.RunFrame();
        return viewport;
    }

    /// <summary>The scene as it is opened, with Paint's brush in hand and nothing taken yet.</summary>
    public ViewportViewModel BuildWithBrush(string entities)
    {
        ViewportViewModel viewport = _builder.Build(ViewportViewModelPaintTestsBuilder.Wall + ", " + entities);
        AddMaterials();
        viewport.Scene.ShowAgain();
        _builder.RunFrame();
        return viewport;
    }

    public SceneEntity Find(string name)
    {
        return _builder.Find(name);
    }

    public void MoveTo(Vector3 place)
    {
        _builder.MoveTo(place);
    }

    /// <summary>A click where the view shows the place, with a frame before it and one after.</summary>
    public void Click(Vector3 place)
    {
        _builder.MoveTo(place);
        _builder.PressAt(place);
        Viewport.PointerReleased();
        _builder.Update();
    }

    public void Scroll(float notches, ChordModifiers held)
    {
        Viewport.Scroll(notches, held);
        _builder.Update();
    }

    /// <summary>The game's decals, the one laid or shown last at the end; those of a tile's picture are gone already, but for their rows.</summary>
    public List<Entity> ListDecals()
    {
        List<Entity> decals = new List<Entity>();
        ReadOnlySpan<Entity> all = Game.Graphics!.Decals.Entities;
        for (int index = 0; index < all.Length; index++)
        {
            if (Game.Entities.IsAlive(all[index]))
            {
                decals.Add(all[index]);
            }
        }

        return decals;
    }

    /// <summary>The one decal the game has; fails when there is another number of them.</summary>
    public Entity FindDecal()
    {
        List<Entity> decals = ListDecals();
        decals.Should().ContainSingle();
        return decals[0];
    }

    /// <summary>How large a decal of the game is in the world.</summary>
    public Vector3 Measure(Entity decal)
    {
        DecalDescription held = Game.Graphics!.Decals.Get(decal);
        Matrix4x4 world = Game.Transforms.GetWorld(decal);
        return held.Size * new Vector3(world.X.Length(), world.Y.Length(), world.Z.Length());
    }

    /// <summary>Which way one of a decal's own ways points in the world.</summary>
    public Vector3 Point(Entity decal, Vector3 own)
    {
        return Vector3.Transform(own, Game.Transforms.GetWorldRotation(decal));
    }

    public Entity FindShown(string name)
    {
        return _builder.Mode.Coats.FindEntity(Find(name));
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private void AddMaterials()
    {
        TextureDescription picture = new TextureDescription(2, 3, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        byte[] pixels = new byte[picture.GetDataSize()];
        Array.Fill(pixels, (byte)255);
        Viewport.Scene.ShowFile("Textures/Poster.dds", DdsFile.Write(picture, pixels));
        AddMaterial(Poster, "\"texture\": \"Textures/Poster.png\"");
        AddMaterial(Stain, "\"tint\": [0.2, 0.1, 0.1], \"stain\": 1");
        Viewport.Scene.ShowFile(Broken, "{ \"parameters\": ");
    }

    private void AddMaterial(string path, string parameters)
    {
        Viewport.Scene.ShowFile(path, "{ \"parent\": \"Engine/Rendering/Masters/Painted.slmaster\", \"parameters\": { " + parameters + " } }");
    }
}
