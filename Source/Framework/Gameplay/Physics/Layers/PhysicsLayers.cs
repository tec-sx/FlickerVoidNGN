using System;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Physics.Layers;

/// <summary>
/// Jolt's tables of what collides with what, from <see cref="PhysicsLayerType"/>: an object layer a type and one for wheels, and
/// four broad-phase layers, the still, the moving (bodies and characters), the debris and the loose, so a query for one kind skips the
/// others' trees. No body is on the wheels' layer: their casts look with it, and so see what is still or moves and no person.
/// </summary>
internal sealed class PhysicsLayers : IDisposable
{
    public const int Count = 6;
    private const int BroadCount = 4;

    public static readonly Jolt.ObjectLayer Wheel = new Jolt.ObjectLayer(5);

    public readonly Jolt.ObjectLayerPairFilterTable Pairs;
    public readonly Jolt.BroadPhaseLayerInterfaceTable Broad;
    public readonly Jolt.ObjectVsBroadPhaseLayerFilterTable ObjectVsBroad;

    public PhysicsLayers()
    {
        Pairs = new Jolt.ObjectLayerPairFilterTable(Count);
        Enable(PhysicsLayerType.Static, PhysicsLayerType.Moving);
        Enable(PhysicsLayerType.Static, PhysicsLayerType.Character);
        Enable(PhysicsLayerType.Static, PhysicsLayerType.Debris);
        Enable(PhysicsLayerType.Moving, PhysicsLayerType.Moving);
        Enable(PhysicsLayerType.Moving, PhysicsLayerType.Character);
        Enable(PhysicsLayerType.Character, PhysicsLayerType.Character);
        Enable(PhysicsLayerType.Loose, PhysicsLayerType.Static);
        Enable(PhysicsLayerType.Loose, PhysicsLayerType.Moving);
        Enable(PhysicsLayerType.Loose, PhysicsLayerType.Character);
        Enable(PhysicsLayerType.Loose, PhysicsLayerType.Loose);
        Pairs.EnableCollision(Wheel, Of(PhysicsLayerType.Static));
        Pairs.EnableCollision(Wheel, Of(PhysicsLayerType.Loose));
        Pairs.EnableCollision(Wheel, Of(PhysicsLayerType.Moving));
        Broad = new Jolt.BroadPhaseLayerInterfaceTable(Count, BroadCount);
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Static), new Jolt.BroadPhaseLayer(0));
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Moving), new Jolt.BroadPhaseLayer(1));
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Character), new Jolt.BroadPhaseLayer(1));
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Debris), new Jolt.BroadPhaseLayer(2));
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Loose), new Jolt.BroadPhaseLayer(3));
        Broad.MapObjectToBroadPhaseLayer(Wheel, new Jolt.BroadPhaseLayer(1));
        ObjectVsBroad = new Jolt.ObjectVsBroadPhaseLayerFilterTable(Broad, BroadCount, Pairs, Count);
    }

    public static Jolt.ObjectLayer Of(PhysicsLayerType layer)
    {
        return new Jolt.ObjectLayer((uint)layer);
    }

    public void Dispose()
    {
        ObjectVsBroad.Dispose();
        Broad.Dispose();
        Pairs.Dispose();
    }

    private void Enable(PhysicsLayerType a, PhysicsLayerType b)
    {
        Pairs.EnableCollision(Of(a), Of(b));
    }
}
