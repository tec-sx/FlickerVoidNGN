using System;
using System.Numerics;
using Straylight.Extensions.Props.Making;
using Straylight.Extensions.Props.Parts;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props;

/// <summary>One placed prop.</summary>
internal struct PropRow
{
    public Entity Entity;
    public PropModel Model;
    public PropPlacement Placed;
    public PropFlags Flags;

    /// <summary>-1 for the plain looks.</summary>
    public int Variant;
    public float Wear;

    /// <summary>Seconds of burning left, and of all it had.</summary>
    public float Burn;
    public float BurnSeconds;

    /// <summary>When it may be heard again, on the game's clock.</summary>
    public double Quiet;

    /// <summary>Who held or threw it last, and until when what it does is theirs.</summary>
    public Entity Hand;
    public double HandUntil;
    public PropRig? Rig;
    public Entity[] Pieces;

    /// <summary>Play has changed it, so saves keep it.</summary>
    public bool IsUsed;

    /// <summary>Where it stood when it was made.</summary>
    public Vector3 MadePosition;
    public Quaternion MadeRotation;

    public readonly bool Has(PropFlags flag)
    {
        return (Flags & flag) != 0;
    }

    public void Set(PropFlags flag, bool on)
    {
        Flags &= ~flag;
        if (on)
        {
            Flags |= flag;
        }
    }
}
