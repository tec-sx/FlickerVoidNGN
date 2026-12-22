using System;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Gameplay.Physics.Layers;

/// <summary>
/// Jolt's tables of what collides with what, from <see cref="PhysicsLayerType"/>: an object layer a type, and three broad-phase
/// layers, the still, the moving (bodies and characters) and the debris, so a query for one kind skips the others' trees.
/// </summary>
internal sealed class PhysicsLayers : IDisposable
{
    public const int Count = 4;
    private const int BroadCount = 3;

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
        Broad = new Jolt.BroadPhaseLayerInterfaceTable(Count, BroadCount);
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Static), new Jolt.BroadPhaseLayer(0));
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Moving), new Jolt.BroadPhaseLayer(1));
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Character), new Jolt.BroadPhaseLayer(1));
        Broad.MapObjectToBroadPhaseLayer(Of(PhysicsLayerType.Debris), new Jolt.BroadPhaseLayer(2));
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
