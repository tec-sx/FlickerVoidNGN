using System;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Joints;

namespace Straylight.Extensions.Props.Parts;

/// <summary>The parts of one prop that move and the lights and sounds on it: only props that have some have one.</summary>
internal sealed class PropRig
{
    /// <summary>An entity and a joint for each group of the model after the first; none for one that came off.</summary>
    public Entity[] Parts = Array.Empty<Entity>();
    public JointHandle[] Joints = Array.Empty<JointHandle>();

    /// <summary>How far each is asked to stand open, 0 to 1, how near it came to that, and how long it has come no nearer.</summary>
    public float[] Shares = Array.Empty<float>();
    public float[] Left = Array.Empty<float>();
    public float[] Stuck = Array.Empty<float>();
    public bool[] Moving = Array.Empty<bool>();

    /// <summary>It was kept from its way once and goes back.</summary>
    public bool[] Turned = Array.Empty<bool>();

    /// <summary>An entity for each light and sound of the file, none for its other helpers.</summary>
    public Entity[] Helpers = Array.Empty<Entity>();
}
