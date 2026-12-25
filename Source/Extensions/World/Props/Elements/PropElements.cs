using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Making;
using Straylight.Extensions.Props.Matter;
using Straylight.Extensions.Props.Parts;
using Straylight.Extensions.Water;
using Straylight.Extensions.Water.Floats;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Props.Elements;

/// <summary>
/// Fire and water on props, by what they are made of. A fire burns as long as the matter and the mass say, blackens the prop at half
/// of it and leaves it burnt, in pieces if it breaks. It never spreads by itself: a rule or the game lights the next. Loose props that
/// are awake are looked for in the water a few times a second, float by their weight and put out what burns.
/// </summary>
public sealed class PropElements
{
    private const float LeastBurn = 5;
    private const float MostBurn = 600;

    // How often awake props look for water, in seconds.
    private const float LookEvery = 0.25f;
    private const int MostFlames = 6;
    private const ulong FlameIds = 2048;
    private const int Sides = 7;

    // How wide the soot under one that burnt lies, by its half width, and how far past it at the most, in metres.
    private const float SootShare = 10;
    private const float SootReach = 1;

    private const float LeastBuoyancy = 0.2f;
    private const float MostBuoyancy = 10;
    internal const float WaterDensity = 1000;

    private static readonly Vector3 FireColor = new Vector3(1, 0.55f, 0.2f);

    // Half of a flame, from its foot to its tip.
    private static readonly Vector2[] FlameOutline = new Vector2[]
    {
        new Vector2(0.10f, 0), new Vector2(0.2f, 0.16f), new Vector2(0.19f, 0.36f), new Vector2(0.11f, 0.62f), new Vector2(0.02f, 1),
    };

    private readonly Game _game;
    private readonly PropTable _props;
    private readonly List<PropFire> _fires = new List<PropFire>();
    private readonly List<Entity> _awake = new List<Entity>();
    private WaterExtension? _water;
    private bool _lookedForWater;
    private Mesh? _flame;
    private float _look;
    private float _time;

    internal PropElements(Game game, PropTable props)
    {
        _game = game;
        _props = props;
    }

    /// <summary>How many burn.</summary>
    public int BurningCount
    {
        get
        {
            return _fires.Count;
        }
    }

    /// <summary>Sets fire to it; false for one that does not burn, burns or is burnt, broken or wet.</summary>
    public bool Ignite(Entity prop, Entity by)
    {
        ref PropRow row = ref _props.Get(prop);
        PropMatter matter = _props.GetMatter(prop);
        PropFlags against = PropFlags.Burning | PropFlags.Burnt | PropFlags.Broken | PropFlags.Wet;
        if (row.Has(against) || !row.Model.File.Burns || matter.BurnSeconds <= 0)
        {
            return false;
        }

        row.BurnSeconds = Math.Clamp(matter.BurnSeconds * MathF.Sqrt(row.Model.Mass), LeastBurn, MostBurn);
        row.Burn = row.BurnSeconds;
        row.IsUsed = true;
        Burn(ref row);
        _props.Tell(PropEventType.Ignited, prop, by, -1, 0);
        return true;
    }

    /// <summary>Puts it out; what the fire blackened stays so.</summary>
    public bool Extinguish(Entity prop, Entity by)
    {
        if (!Stop(prop))
        {
            return false;
        }

        _props.Tell(PropEventType.Extinguished, prop, by, -1, 0);
        return true;
    }

    /// <summary>Pours water over it: it is put out, and catches no fire until it is dried.</summary>
    public void Douse(Entity prop, Entity by)
    {
        Extinguish(prop, by);
        _props.Get(prop).Set(PropFlags.Wet, true);
    }

    public void Dry(Entity prop)
    {
        _props.Get(prop).Set(PropFlags.Wet, false);
    }

    /// <summary>Seconds of fire left in it; 0 for one that does not burn.</summary>
    public float GetBurn(Entity prop)
    {
        ref PropRow row = ref _props.Get(prop);
        if (!row.Has(PropFlags.Burning))
        {
            return 0;
        }

        return row.Burn;
    }

    /// <summary>Lights the fire of a row that says how long it burns.</summary>
    internal void Burn(ref PropRow row)
    {
        row.Set(PropFlags.Burning, true);
        PropFire fire = new PropFire(row.Entity);
        _fires.Add(fire);
        if (_game.Graphics is not null)
        {
            Kindle(in row, fire);
        }
    }

    internal void Forget(Entity prop)
    {
        Stop(prop);
        _awake.Remove(prop);
        if (_water is not null && _water.Floats.Has(prop))
        {
            _water.Floats.Remove(prop);
        }
    }

    /// <summary>A prop or a piece that woke is looked for in the water until it sleeps.</summary>
    internal void Follow(Entity entity)
    {
        if (!_awake.Contains(entity))
        {
            _awake.Add(entity);
        }
    }

    internal void Update(float seconds)
    {
        _time += seconds;
        for (int i = _fires.Count - 1; i >= 0; i--)
        {
            Entity prop = _fires[i].Prop;
            ref PropRow row = ref _props.Get(prop);
            row.Burn -= seconds;
            if (!row.Has(PropFlags.Charred) && row.Burn < row.BurnSeconds / 2)
            {
                row.Set(PropFlags.Charred, true);
                _props.Paint(in row);
            }

            if (row.Burn <= 0)
            {
                BurnOut(prop);
            }
            else
            {
                Flicker(_fires[i], row.Burn / row.BurnSeconds);
            }
        }

        _look += seconds;
        if (_look < LookEvery)
        {
            return;
        }

        _look = 0;
        for (int i = _awake.Count - 1; i >= 0; i--)
        {
            if (!LookForWater(_awake[i]))
            {
                _awake.RemoveAt(i);
            }
        }
    }

    internal void Clear()
    {
        _flame?.Dispose();
        _flame = null;
    }

    private void BurnOut(Entity prop)
    {
        Stop(prop);
        ref PropRow row = ref _props.Get(prop);
        row.Set(PropFlags.Burnt, true);
        Vector3 at = _game.Transforms.GetWorldPosition(prop);
        Bounds box = row.Model.Bounds;
        float width = MathF.Max(box.Extents.X, box.Extents.Z);
        float soot = MathF.Min(SootShare * width, 2 * (width + SootReach));
        _props.Marks.Add(row.Model.File, PropsExtension.ScorchMaterial, at, soot);
        _props.Tell(PropEventType.BurntOut, prop, Entity.None, -1, 0);
        _props.Pieces.Break(prop, at, 0.5f, Entity.None);
    }

    private bool Stop(Entity prop)
    {
        ref PropRow row = ref _props.Get(prop);
        if (!row.Has(PropFlags.Burning))
        {
            return false;
        }

        row.Set(PropFlags.Burning, false);
        for (int i = _fires.Count - 1; i >= 0; i--)
        {
            if (_fires[i].Prop != prop)
            {
                continue;
            }

            _props.DestroyOwn(_fires[i].Light);
            for (int flame = 0; flame < _fires[i].Flames.Length; flame++)
            {
                _props.DestroyOwn(_fires[i].Flames[flame]);
            }

            _fires.RemoveAt(i);
        }

        return true;
    }

    // Flames stand on the top of its parts, spread by the golden angle, and one light over them all.
    private void Kindle(in PropRow row, PropFire fire)
    {
        Bounds box = row.Model.Bounds;
        Vector3 size = box.Extents * 2;
        int count = Math.Clamp((int)MathF.Round(MathF.Sqrt(size.X * size.Z) * 8), 1, MostFlames);
        fire.Height = Math.Clamp((size.X + size.Y + size.Z) / 3 * 0.9f, 0.12f, 0.9f);
        fire.Flames = new Entity[count];
        Material? material = _props.FindMaterial(PropsExtension.FlameMaterial);
        for (int i = 0; i < count; i++)
        {
            float turn = i * 2.4f;
            float reach = MathF.Sqrt((i + 0.35f) / count) * 0.8f;
            Transform place = Transform.Identity;
            place.Position = box.Center + new Vector3(MathF.Cos(turn) * reach * box.Extents.X, 0, MathF.Sin(turn) * reach * box.Extents.Z);
            place.Position.Y = box.Min.Y + (size.Y * (0.35f + (0.5f * (1 - reach))));
            fire.Flames[i] = _props.MakeOwn(in row, FlameIds + (ulong)i, "Flame", in place, row.Entity);
            if (material is not null)
            {
                Mesh mesh = GetFlame();
                Material[] looks = new Material[] { material };
                _game.Graphics!.Meshes.AddOwned(fire.Flames[i], mesh, looks, MeshFlags.None);
            }
        }

        Transform over = Transform.Identity;
        over.Position = new Vector3(box.Center.X, box.Max.Y + (fire.Height * 0.5f), box.Center.Z);
        fire.Light = _props.MakeOwn(in row, FlameIds + MostFlames, "Fire", in over, row.Entity);
        PointLight light = PointLight.Default();
        light.Color = FireColor;
        light.Intensity = 0;
        light.Range = 2 + (5 * fire.Height);
        light.CastsShadows = false;
        _game.Graphics!.Lights.AddPoint(fire.Light, in light);
        if (_game.Audio is not null)
        {
            _game.Audio.Emitters.Add(fire.Light, PropsExtension.FireSound, true);
        }
    }

    // Upright whatever way the prop lies, small at first and at the end.
    private void Flicker(PropFire fire, float left)
    {
        float grown = MathF.Min(MathF.Min((1 - left) * 8, left * 5) + 0.15f, 1);
        for (int i = 0; i < fire.Flames.Length; i++)
        {
            Quaternion over = _game.Transforms.GetWorldRotation(_game.Transforms.GetParent(fire.Flames[i]));
            float unrest = PropLights.GetTremble(_time * 1.3f, i + (int)(fire.Prop.Value % 31));
            float high = fire.Height * grown * (0.7f + (0.5f * unrest));
            float wide = fire.Height * grown * (1.05f - (0.25f * unrest));
            Transform place = _game.Transforms.GetLocal(fire.Flames[i]);
            Quaternion spun = Quaternion.CreateFromYawPitchRoll(i * 1.7f, 0.12f * (unrest - 0.4f), 0);
            place.Rotation = Quaternion.Normalize(Quaternion.Inverse(over) * spun);
            place.Scale = new Vector3(wide, high, wide);
            _game.Transforms.SetLocal(fire.Flames[i], in place);
        }

        if (!fire.Light.IsNone)
        {
            float shine = (0.6f + (0.4f * (1 - PropLights.GetTremble(_time, 3)))) * grown;
            _game.Graphics!.Lights.SetColor(fire.Light, FireColor, 14 * fire.Height * shine);
        }
    }

    // False once it need not be looked at again: it sleeps or is gone.
    private bool LookForWater(Entity entity)
    {
        if (!_lookedForWater)
        {
            _lookedForWater = true;
            _game.Modules.TryGet(out _water);
        }

        Entity prop = _props.FindProp(entity);
        if (_water is null || prop.IsNone || !_game.Physics.HasBody(entity))
        {
            return false;
        }

        ref PropRow row = ref _props.Get(prop);
        ModelGroup? group = FindGroup(in row, entity);
        Vector3 at = _game.Transforms.GetWorldPosition(entity);
        float level;
        float depth;
        bool isIn = _water.Waters.TryGetLevel(at.X, at.Z, out level, out depth) && group is not null && at.Y + group.Bounds.Min.Y < level;
        if (!isIn)
        {
            if (_water.Floats.Has(entity) && _water.Floats.IsOwned(entity))
            {
                _water.Floats.Remove(entity);
                row.Set(PropFlags.Afloat, false);
            }

            return _game.Physics.IsAwake(entity);
        }

        if (!_water.Floats.Has(entity))
        {
            FloatDescription floats = FloatDescription.Default();
            floats.Buoyancy = Math.Clamp(WaterDensity * group!.Volume / group.Mass, LeastBuoyancy, MostBuoyancy);
            floats.AngularDrag = 0.3f;
            _water.Floats.AddOwned(entity, in floats);
        }

        if (entity == prop && !row.Has(PropFlags.Afloat))
        {
            row.Set(PropFlags.Afloat | PropFlags.Wet, true);
            _props.Tell(PropEventType.FellIn, prop, row.Hand, -1, 0);
            if (Stop(prop))
            {
                _props.Tell(PropEventType.Extinguished, prop, Entity.None, -1, 0);
            }
        }

        return _game.Physics.IsAwake(entity);
    }

    private static ModelGroup? FindGroup(in PropRow row, Entity entity)
    {
        if (entity == row.Entity)
        {
            if (row.Has(PropFlags.Broken))
            {
                return row.Model.GetRest();
            }

            return row.Model.Groups[0];
        }

        int piece = Array.IndexOf(row.Pieces, entity);
        if (piece >= 0)
        {
            return row.Model.GetPieces()[piece];
        }

        return null;
    }

    private Mesh GetFlame()
    {
        if (_flame is null)
        {
            PropShapes shapes = new PropShapes();
            Solid solid = shapes.MakeLathe(FlameOutline, Sides, 0);
            SolidMerge merge = new SolidMerge();
            merge.Append(solid);
            merge.EndRun();
            MeshData data = merge.ToMeshData();
            _flame = _game.Engine.Graphics!.Meshes.Add("Prop/Flame", in data);
        }

        return _flame;
    }
}
