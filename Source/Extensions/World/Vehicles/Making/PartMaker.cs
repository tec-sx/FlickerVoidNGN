using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Vehicles.Making;

/// <summary>Makes a part from its pieces: their solids and their mirrored twins, and one mesh with a run of triangles for each material on each side of the vehicle.</summary>
internal sealed class PartMaker
{
    // In metres: how far outside its lens a lamp's light stands.
    private const float LampOut = 0.06f;

    private readonly SolidMerge _merge = new SolidMerge();
    private readonly List<Solid> _solids = new List<Solid>();
    private readonly List<int> _slotOf = new List<int>();
    private readonly List<LookSlot> _slots = new List<LookSlot>();
    private readonly List<ModelLamp> _lamps = new List<ModelLamp>();

    /// <summary>The part, without its mesh, about the origin given, or about its own middle when none is.</summary>
    public ModelPart Make(VehicleFile file, VehiclePiece[] pieces, Vector3? origin, in VehicleSides sides)
    {
        ModelPart part = new ModelPart();
        _solids.Clear();
        _slotOf.Clear();
        _slots.Clear();
        _lamps.Clear();
        for (int i = 0; i < pieces.Length; i++)
        {
            Solid solid = PieceMaker.Make(in pieces[i]);
            int material = file.FindMaterial(pieces[i].Material);
            Keep(part, solid, material, pieces[i].Lamp, in sides);
            if (pieces[i].Mirror)
            {
                Solid twin = PieceMaker.MakeTwin(solid);
                Keep(part, twin, material, pieces[i].Lamp, in sides);
            }
        }

        if (origin.HasValue)
        {
            part.Origin = origin.Value;
        }
        else if (!part.Bounds.IsEmpty)
        {
            part.Origin = part.Bounds.Center;
        }

        Matrix4x4 back = Matrix4x4.CreateTranslation(-part.Origin);
        part.Solids = new Solid[_solids.Count];
        for (int i = 0; i < _solids.Count; i++)
        {
            part.Solids[i] = _solids[i].Transform(in back);
        }

        part.Side = sides.FindSide(in part.Bounds);
        part.Slots = _slots.ToArray();
        part.Lamps = _lamps.ToArray();
        for (int i = 0; i < part.Lamps.Length; i++)
        {
            part.Lamps[i].Position -= part.Origin;
        }

        return part;
    }

    /// <summary>The mesh of the part made last, which holds until the next is made.</summary>
    public MeshData MakeMesh(ModelPart part)
    {
        _merge.Clear();
        for (int slot = 0; slot < part.Slots.Length; slot++)
        {
            for (int i = 0; i < part.Solids.Length; i++)
            {
                if (_slotOf[i] == slot)
                {
                    _merge.Append(part.Solids[i]);
                }
            }

            _merge.EndRun();
        }

        return _merge.ToMeshData();
    }

    private void Keep(ModelPart part, Solid solid, int material, VehicleLampType lamp, in VehicleSides sides)
    {
        Bounds box = solid.GetBounds();
        LookSlot slot = new LookSlot();
        slot.Material = material;
        slot.Side = sides.FindSide(in box);
        slot.Lamp = lamp;
        slot.IsLeft = lamp == VehicleLampType.Indicator && box.Center.X > 0;
        if (lamp != VehicleLampType.None)
        {
            _lamps.Add(MakeLamp(in slot, in box, in sides));
        }

        int found = -1;
        for (int i = 0; i < _slots.Count; i++)
        {
            LookSlot other = _slots[i];
            if (other.Material == slot.Material && other.Side == slot.Side && other.Lamp == slot.Lamp && other.IsLeft == slot.IsLeft)
            {
                found = i;
            }
        }

        if (found < 0)
        {
            found = _slots.Count;
            _slots.Add(slot);
        }

        _solids.Add(solid);
        _slotOf.Add(found);
        part.Bounds = part.Bounds.Include(box);
    }

    // The light stands outside the lens, ahead of it or behind, so that the lens and the body do not shade it.
    private static ModelLamp MakeLamp(in LookSlot slot, in Bounds box, in VehicleSides sides)
    {
        ModelLamp lamp = new ModelLamp();
        lamp.Type = slot.Lamp;
        lamp.Side = slot.Side;
        lamp.IsLeft = slot.IsLeft;
        lamp.ShinesBack = sides.IsBehind(box.Center);
        lamp.Position = box.Center;
        lamp.Position.Z = box.Max.Z + LampOut;
        if (lamp.ShinesBack)
        {
            lamp.Position.Z = box.Min.Z - LampOut;
        }

        return lamp;
    }
}
