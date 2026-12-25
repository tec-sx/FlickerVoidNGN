using System.Collections.Generic;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Physics.Layers;

/// <summary>Gathers the bodies a query comes near without letting it meet them, then lets it meet one of them at a time.</summary>
internal sealed class NearFilter : Jolt.BodyFilter
{
    private readonly List<uint> _ids = new List<uint>();
    private bool _isGathering;
    private uint _let;

    public int Count
    {
        get
        {
            return _ids.Count;
        }
    }

    public void Gather()
    {
        _ids.Clear();
        _isGathering = true;
    }

    /// <summary>The next query meets this one alone, whose id it gives.</summary>
    public uint Let(int index)
    {
        _isGathering = false;
        _let = _ids[index];
        return _let;
    }

    protected override bool ShouldCollide(Jolt.BodyID id)
    {
        if (_isGathering)
        {
            _ids.Add(id.ID);
            return false;
        }

        return id.ID == _let;
    }

    protected override bool ShouldCollideLocked(Jolt.Body body)
    {
        return true;
    }
}
