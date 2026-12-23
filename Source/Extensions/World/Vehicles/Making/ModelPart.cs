using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Extensions.Vehicles.Making;

/// <summary>A part, or the wheel, as made from its pieces: about its origin, which is its pivot when it turns, a wheel's axle, or its own middle.</summary>
internal sealed class ModelPart
{
    public Vector3 Origin;

    /// <summary>In the vehicle's space.</summary>
    public Bounds Bounds = Bounds.Empty;

    public VehicleSideType Side;

    /// <summary>The pieces' solids, about the origin.</summary>
    public Solid[] Solids = Array.Empty<Solid>();

    /// <summary>What it is drawn with, a run of triangles a slot; null in a game that does not draw.</summary>
    public Mesh? Mesh;
    public LookSlot[] Slots = Array.Empty<LookSlot>();

    /// <summary>The lamps in it, their places about the origin.</summary>
    public ModelLamp[] Lamps = Array.Empty<ModelLamp>();

    /// <summary>What it falls as once it came off; made when the first does.</summary>
    public ShapeHandle Loose = ShapeHandle.None;
}
