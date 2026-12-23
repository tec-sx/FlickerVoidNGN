using System;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Batches;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Kits.Handling;

/// <summary>
/// The picture of what the player aims: a string of beads along the throw, smaller toward its end, and a ring where the thing would
/// come down or be put. One batch of beads and one of the ring, laid again while the aim moves and hidden while there is none.
/// </summary>
internal sealed class ThrowArc
{
    private const string LookFile = "Kits/Handling/Aim.slmat";

    // The places of a throw's path, every so many of which has a bead.
    private const int Places = 40;
    private const int Every = 2;
    private const int RingSides = 40;

    // In metres.
    private const float LargestBead = 0.05f;
    private const float SmallestBead = 0.018f;
    private const float RingRadius = 0.26f;
    private const float RingWidth = 0.035f;
    private const float Over = 0.02f;

    private readonly Game _game;
    private readonly Hands _hands;
    private readonly Vector3[] _path = new Vector3[Places];
    private readonly Instance[] _beads = new Instance[Places];
    private readonly Instance[] _ring = new Instance[1];
    private Mesh? _beadMesh;
    private Mesh? _ringMesh;
    private BatchHandle _beadBatch;
    private BatchHandle _ringBatch;
    private bool _isShown;

    public ThrowArc(Game game, Hands hands)
    {
        _game = game;
        _hands = hands;
    }

    public void Show(Entity who)
    {
        Vector3 aim;
        if (!_hands.TryGetAim(who, out aim))
        {
            Hide();
            return;
        }

        int beads = 0;
        if (!_hands.CanPutAt(who, aim))
        {
            int places = _hands.GetThrowPath(who, aim, _path);
            aim = _path[places - 1];
            for (int i = Every; i < places - 1; i += Every)
            {
                _beads[beads] = new Instance(_path[i], 0, 1 - ((float)i / places), 0, 0);
                beads++;
            }
        }

        InstanceBatchTable batches = _game.Graphics!.Batches;
        if (!batches.IsValid(_beadBatch) && !TryMake())
        {
            return;
        }

        _ring[0] = new Instance(aim + new Vector3(0, Over, 0), 0, 1, 0, 0);
        batches.Update(_beadBatch, new ReadOnlySpan<Instance>(_beads, 0, beads));
        batches.Update(_ringBatch, _ring);
        batches.SetVisible(_beadBatch, beads > 0);
        batches.SetVisible(_ringBatch, true);
        _isShown = true;
    }

    public void Clear()
    {
        InstanceBatchTable batches = _game.Graphics!.Batches;
        batches.Remove(_beadBatch);
        batches.Remove(_ringBatch);
        _beadMesh?.Dispose();
        _ringMesh?.Dispose();
        _beadMesh = null;
        _ringMesh = null;
    }

    private void Hide()
    {
        if (_isShown)
        {
            _isShown = false;
            _game.Graphics!.Batches.SetVisible(_beadBatch, false);
            _game.Graphics.Batches.SetVisible(_ringBatch, false);
        }
    }

    private bool TryMake()
    {
        Material? look;
        string? problem;
        if (!_game.Engine.Resources.TryLoad<Material>(LookFile, out look, out problem))
        {
            return false;
        }

        MeshTable meshes = _game.Engine.Graphics!.Meshes;
        InstanceBatchTable batches = _game.Graphics!.Batches;
        _beadMesh = MakeBead(meshes);
        _ringMesh = MakeRing(meshes);
        Material[] looks = new Material[] { look! };
        _beadBatch = batches.Add(_beadMesh, looks, _beads, SmallestBead, LargestBead, RenderLayers.World);
        _ringBatch = batches.Add(_ringMesh, looks, _ring, 1, 1, RenderLayers.World);
        batches.SetShadow(_beadBatch, false, null);
        batches.SetShadow(_ringBatch, false, null);
        return true;
    }

    // An octahedron: a bead is a few pixels.
    private static Mesh MakeBead(MeshTable meshes)
    {
        Vector3[] positions = new Vector3[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ };
        uint[] indices = new uint[] { 0, 1, 2, 2, 1, 3, 3, 1, 5, 5, 1, 0, 2, 4, 0, 3, 4, 2, 5, 4, 3, 0, 4, 5 };
        VertexAttributes[] attributes = new VertexAttributes[positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            attributes[i] = new VertexAttributes(positions[i], Vector2.Zero);
        }

        return Add(meshes, "Handling/Bead", positions, attributes, indices);
    }

    private static Mesh MakeRing(MeshTable meshes)
    {
        Vector3[] positions = new Vector3[RingSides * 2];
        VertexAttributes[] attributes = new VertexAttributes[RingSides * 2];
        uint[] indices = new uint[RingSides * 6];
        for (int i = 0; i < RingSides; i++)
        {
            float angle = i * MathF.Tau / RingSides;
            Vector3 way = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
            positions[i * 2] = way * RingRadius;
            positions[(i * 2) + 1] = way * (RingRadius - RingWidth);
            attributes[i * 2] = new VertexAttributes(Vector3.UnitY, Vector2.Zero);
            attributes[(i * 2) + 1] = attributes[i * 2];
            uint outer = (uint)(i * 2);
            uint next = (uint)((i + 1) % RingSides * 2);
            int at = i * 6;
            indices[at] = outer;
            indices[at + 1] = outer + 1;
            indices[at + 2] = next;
            indices[at + 3] = next;
            indices[at + 4] = outer + 1;
            indices[at + 5] = next + 1;
        }

        return Add(meshes, "Handling/Ring", positions, attributes, indices);
    }

    private static Mesh Add(MeshTable meshes, string name, Vector3[] positions, VertexAttributes[] attributes, uint[] indices)
    {
        MeshData data = new MeshData();
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = indices;
        data.Parts = new MeshPart[] { new MeshPart(0, indices.Length, 0, positions.Length) };
        return meshes.Add(name, in data);
    }
}
