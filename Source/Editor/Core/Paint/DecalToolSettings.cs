using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Game;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;

using StraylightGame = Straylight.Framework.Game;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// What the decal tool has in hand: the scene's decals as tiles, and how the next of the one in hand is laid. Each material keeps its
/// own, which it has at first from the last decal of it in the scene.
/// </summary>
public sealed class DecalToolSettings : PaintPalette
{
    public const double Least = 0.01;
    public const double MostWidth = 100;
    public const double MostDepth = 20;

    private const string MaterialKey = "material";

    private readonly Dictionary<string, DecalLook> _looks = new Dictionary<string, DecalLook>(ResourcePath.Comparer);
    private DecalLook _look = new DecalLook();

    public override string PickerName
    {
        get { return "Other"; }
    }

    /// <summary>How the next one lies, in a few words.</summary>
    public string Summary
    {
        get { return Width.ToString("0.##") + " m, " + Turn.ToString("0.#") + "°"; }
    }

    /// <summary>Counts what is changed by hand, so the tool tells that from what follows a decal laid.</summary>
    public int Version { get; private set; }

    public double Width
    {
        get { return Math.Round(_look.Width, 3); }
        set { Change(ref _look.Width, Math.Clamp(value, Least, MostWidth)); }
    }

    public double Depth
    {
        get { return Math.Round(_look.Depth, 3); }
        set { Change(ref _look.Depth, Math.Clamp(value, Least, MostDepth)); }
    }

    /// <summary>Degrees counterclockwise from upright, from -180 to 180; more goes on round.</summary>
    public double Turn
    {
        get { return Math.Round(_look.Turn, 1); }
        set { Change(ref _look.Turn, Math.IEEERemainder(value, 360)); }
    }

    /// <summary>In percent.</summary>
    public double Opacity
    {
        get { return Math.Round(_look.Opacity * 100); }
        set { Change(ref _look.Opacity, Math.Clamp(value / 100, 0, 1)); }
    }

    /// <summary>Each one laid is turned another way.</summary>
    public bool TurnsAtRandom
    {
        get { return _look.TurnsAtRandom; }
        set
        {
            _look.TurnsAtRandom = value;
            if (value)
            {
                TurnAnew();
            }

            Version++;
            OnPropertyChanged(string.Empty);
        }
    }

    /// <summary>Another turn for the next one, where each has its own.</summary>
    internal void TurnAnew()
    {
        if (_look.TurnsAtRandom)
        {
            _look.Turn = Random.Shared.Next(-179, 181);
            OnPropertyChanged(string.Empty);
        }
    }

    /// <summary>The next one as it is laid; the material is one the game has read.</summary>
    internal DecalDescription Describe(Material material)
    {
        float width = (float)Width;
        float height = PaintPreview.FindHeight(Mode.Scene.Game, material, width);
        DecalDescription decal = new DecalDescription(material, new Vector3(width, height, (float)Depth));
        decal.Opacity = (float)_look.Opacity;
        decal.Order = _look.Order;
        decal.Tiling = _look.Tiling;
        return decal;
    }

    /// <summary>Gives a new entity of the scene the rows of the next one, with nothing in them that is at its default.</summary>
    internal void Write(JsonObject entry, Material material)
    {
        DecalDescription decal = Describe(material);
        JsonArray size = new JsonArray();
        size.Add(Width);
        size.Add(Math.Round(decal.Size.Y, 3));
        size.Add(Depth);
        JsonObject volume = new JsonObject();
        volume["shape"] = "box";
        volume["size"] = size;
        entry["volume"] = volume;
        JsonObject row = new JsonObject();
        row[MaterialKey] = Material;
        if (_look.Opacity < 1)
        {
            row["opacity"] = Math.Round(_look.Opacity, 3);
        }

        if (_look.Order != 0)
        {
            row["order"] = _look.Order;
        }

        if (_look.Tiling != Vector2.One)
        {
            JsonArray tiling = new JsonArray();
            tiling.Add(Math.Round(_look.Tiling.X, 3));
            tiling.Add(Math.Round(_look.Tiling.Y, 3));
            row["tiling"] = tiling;
        }

        entry[PaintTools.DecalKind] = row;
    }

    /// <summary>Takes one of the scene's decals over: its material in hand, laid as it is.</summary>
    internal void TakeOver(SceneEntity decal)
    {
        string material = FindMaterial(decal);
        if (material.Length == 0)
        {
            return;
        }

        DecalLook look = Read(decal);
        StraylightGame game = Mode.Scene.Game;
        Entity entity = Mode.Coats.FindEntity(decal);
        if (!entity.IsNone)
        {
            Entity under = game.Transforms.GetParent(entity);
            Matrix4x4 thing = under.IsNone ? Matrix4x4.Identity : game.Transforms.GetWorld(under);
            Quaternion rotation = game.Transforms.GetWorldRotation(entity);
            Vector3 normal = Vector3.Transform(Vector3.UnitZ, rotation);
            Vector3 up = DecalPose.FindUp(normal, in thing, Mode.Camera.Right);
            look.Turn = DecalPose.FindTurn(rotation, up);
        }

        _looks[material] = look;
        Material = material;
        Taken();
    }

    protected override void Collect(List<PaintTile> tiles)
    {
        IReadOnlyList<SceneEntity> entities = Mode.Scene.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            string material = FindMaterial(entities[index]);
            int before = tiles.Count;
            if (material.Length > 0)
            {
                Add(tiles, material, 0);
            }

            // The first of each tells what they lie on.
            string under;
            if (tiles.Count > before && TryFindUnder(entities[index], out under) && tiles[before].Under != under)
            {
                tiles[before].Under = under;
                tiles[before].IsDrawn = false;
            }
        }
    }

    protected override TilePicture? Draw(PaintPreview preview, PaintTile tile)
    {
        DecalLook look = FindLook(tile.Material);
        return preview.DrawDecal(tile.Material, tile.Under, (float)look.Width);
    }

    protected override void Taken()
    {
        _look = Material.Length > 0 ? FindLook(Material) : new DecalLook();
        Version++;
        OnPropertyChanged(string.Empty);
    }

    // Of one of the scene's own rows; empty for what is no decal, and for one without a material.
    private static string FindMaterial(SceneEntity entity)
    {
        JsonObject? row = entity.Entry[PaintTools.DecalKind] as JsonObject;
        JsonValue? value = row is null ? null : row[MaterialKey] as JsonValue;
        string? material;
        return value is not null && value.TryGetValue(out material) ? material : string.Empty;
    }

    private DecalLook FindLook(string material)
    {
        DecalLook? look;
        if (_looks.TryGetValue(material, out look))
        {
            return look;
        }

        look = new DecalLook();
        IReadOnlyList<SceneEntity> entities = Mode.Scene.Entities;
        for (int index = entities.Count - 1; index >= 0; index--)
        {
            if (ResourcePath.Comparer.Equals(FindMaterial(entities[index]), material))
            {
                look = Read(entities[index]);
                break;
            }
        }

        _looks.Add(material, look);
        return look;
    }

    // The material of what its middle lies on; false where the game shows none of it or nothing is there.
    private bool TryFindUnder(SceneEntity decal, out string under)
    {
        under = string.Empty;
        StraylightGame game = Mode.Scene.Game;
        Entity entity = Mode.Coats.FindEntity(decal);
        if (entity.IsNone || !game.Graphics!.Decals.Has(entity))
        {
            return false;
        }

        Matrix4x4 world = game.Transforms.GetWorld(entity);
        Vector3 half = new Vector3(world.M31, world.M32, world.M33) * (game.Graphics.Decals.Get(entity).Size.Z / 2);
        float depth = 2 * half.Length();
        if (!(depth > 0))
        {
            return false;
        }

        Ray ray = new Ray(world.Translation + half, Vector3.Normalize(-half));
        SurfaceHit hit;
        if (!Mode.Surfaces.TryPick(in ray, out hit) || hit.Distance > depth)
        {
            return false;
        }

        under = Mode.Surfaces.FindMaterial(in hit);
        return true;
    }

    // All of it but the turn, as the game has it; one the game doesn't show is as a new one.
    private DecalLook Read(SceneEntity decal)
    {
        Mode.Scene.ShowChanges();
        DecalLook look = new DecalLook();
        StraylightGame game = Mode.Scene.Game;
        Entity entity = Mode.Coats.FindEntity(decal);
        if (entity.IsNone || !game.Graphics!.Decals.Has(entity))
        {
            return look;
        }

        DecalDescription held = game.Graphics.Decals.Get(entity);
        Matrix4x4 world = game.Transforms.GetWorld(entity);
        look.Width = Math.Clamp(held.Size.X * world.X.Length(), Least, MostWidth);
        look.Depth = Math.Clamp(held.Size.Z * world.Z.Length(), Least, MostDepth);
        look.Opacity = held.Opacity;
        look.Order = held.Order;
        look.Tiling = held.Tiling;
        return look;
    }

    private void Change(ref double value, double wanted)
    {
        value = wanted;
        Version++;
        OnPropertyChanged(string.Empty);
    }
}
