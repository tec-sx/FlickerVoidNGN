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
    // Faces that turn less than this against each other, 40 degrees, are shaded as one round one.
    private const float RoundCosine = 0.766f;

    // In metres: how far outside its lens a lamp's light stands.
    private const float LampOut = 0.06f;

    private readonly SolidTriangles _triangles = new SolidTriangles();
    private readonly List<Solid> _solids = new List<Solid>();
    private readonly List<int> _slotOf = new List<int>();
    private readonly List<LookSlot> _slots = new List<LookSlot>();
    private readonly List<ModelLamp> _lamps = new List<ModelLamp>();
    private readonly List<MeshPart> _runs = new List<MeshPart>();
    private Vector3[] _positions = new Vector3[256];
    private VertexAttributes[] _attributes = new VertexAttributes[256];
    private uint[] _indices = new uint[512];
    private Vector3[] _flat = new Vector3[256];
    private int _vertexCount;
    private int _indexCount;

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
        _runs.Clear();
        _vertexCount = 0;
        _indexCount = 0;
        for (int slot = 0; slot < part.Slots.Length; slot++)
        {
            int firstVertex = _vertexCount;
            int firstIndex = _indexCount;
            for (int i = 0; i < part.Solids.Length; i++)
            {
                if (_slotOf[i] == slot)
                {
                    Append(part.Solids[i]);
                }
            }

            _runs.Add(new MeshPart(firstIndex, _indexCount - firstIndex, firstVertex, _vertexCount - firstVertex));
        }

        MeshData data = new MeshData();
        data.Positions = new ReadOnlySpan<Vector3>(_positions, 0, _vertexCount);
        data.Attributes = new ReadOnlySpan<VertexAttributes>(_attributes, 0, _vertexCount);
        data.Indices = new ReadOnlySpan<uint>(_indices, 0, _indexCount);
        data.Parts = _runs.ToArray();
        return data;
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

    private void Append(Solid solid)
    {
        _triangles.Write(solid);
        int count = _triangles.VertexCount;
        int first = _vertexCount;
        if (first + count > _positions.Length)
        {
            int size = Math.Max(first + count, _positions.Length * 2);
            Array.Resize(ref _positions, size);
            Array.Resize(ref _attributes, size);
        }

        if (_indexCount + _triangles.IndexCount > _indices.Length)
        {
            int size = Math.Max(_indexCount + _triangles.IndexCount, _indices.Length * 2);
            Array.Resize(ref _indices, size);
        }

        Array.Copy(_triangles.Positions, 0, _positions, first, count);
        Array.Copy(_triangles.Attributes, 0, _attributes, first, count);
        for (int i = 0; i < _triangles.IndexCount; i++)
        {
            _indices[_indexCount + i] = _triangles.Indices[i] + (uint)first;
        }

        Round(first, count);
        _vertexCount += count;
        _indexCount += _triangles.IndexCount;
    }

    // A vertex takes the middle of the normals of the faces that meet at its place without an edge between them. A solid's faces
    // come out with vertices of their own, so each is one face's.
    private void Round(int first, int count)
    {
        if (_flat.Length < count)
        {
            _flat = new Vector3[count * 2];
        }

        for (int i = 0; i < count; i++)
        {
            _flat[i] = _attributes[first + i].Normal;
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 position = _positions[first + i];
            Vector3 normal = _flat[i];
            Vector3 sum = Vector3.Zero;
            for (int other = 0; other < count; other++)
            {
                if (_positions[first + other] == position && Vector3.Dot(normal, _flat[other]) > RoundCosine)
                {
                    sum += _flat[other];
                }
            }

            _attributes[first + i].Normal = Vector3.Normalize(sum);
        }
    }
}
