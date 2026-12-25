using System;
using System.Numerics;
using Straylight.Extensions.Acts.Files;

namespace Straylight.Extensions.Acts.Placing;

/// <summary>Where an act takes place: the spot, and from it the mark of each role and the points where hands meet, so moving the spot moves them all.</summary>
public sealed class ActLayout
{
    public const int MostMeets = 8;

    /// <summary>How near to a mark, in metres, the last step is taken straight onto it, without a way found.</summary>
    public const float LastStep = 0.5f;

    /// <summary>The marks from the spot: right (x), over the ground (y) and ahead (z).</summary>
    private readonly Vector3[] _marks = new Vector3[ActFile.MostRoles];
    private readonly float[] _facings = new float[ActFile.MostRoles];
    private readonly Vector3[] _meets = new Vector3[MostMeets];

    /// <summary>The spot, on the ground.</summary>
    public Vector3 Spot;

    /// <summary>The way ahead of it, in radians about the vertical.</summary>
    public float Yaw;

    /// <summary>By how much that is turned from the way of the thing it is at, in radians; the things keep their own.</summary>
    public float Turned;

    public Quaternion Rotation
    {
        get
        {
            return Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw);
        }
    }

    public Vector3 GetMark(int role)
    {
        return ToWorld(_marks[role]);
    }

    /// <summary>The way they face on their mark, in radians about the vertical.</summary>
    public float GetFacing(int role)
    {
        return Yaw + _facings[role];
    }

    public Vector3 GetMeet(int meet)
    {
        return ToWorld(_meets[meet]);
    }

    /// <summary>The mark, metres to the right of the spot, over its ground and ahead of it.</summary>
    public Vector3 GetOffset(int role)
    {
        return _marks[role];
    }

    public void SetMark(int role, Vector3 offset, float facing)
    {
        _marks[role] = offset;
        _facings[role] = facing;
    }

    public void SetMeet(int meet, Vector3 offset)
    {
        _meets[meet] = offset;
    }

    /// <summary>The mark at a place of the world, facing the way of the angle.</summary>
    public void SetMarkAt(int role, Vector3 place, float yaw)
    {
        _marks[role] = ToOffset(place);
        _facings[role] = yaw - Yaw;
    }

    /// <summary>The point where hands meet at a place of the world.</summary>
    public void SetMeetAt(int meet, Vector3 place)
    {
        _meets[meet] = ToOffset(place);
    }

    public void CopyFrom(ActLayout other)
    {
        Spot = other.Spot;
        Yaw = other.Yaw;
        Turned = other.Turned;
        Array.Copy(other._marks, _marks, _marks.Length);
        Array.Copy(other._facings, _facings, _facings.Length);
        Array.Copy(other._meets, _meets, _meets.Length);
    }

    private Vector3 ToOffset(Vector3 place)
    {
        Quaternion back = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -Yaw);
        Vector3 local = Vector3.Transform(place - Spot, back);
        return new Vector3(-local.X, local.Y, local.Z);
    }

    // Who looks along Z has X on the left.
    private Vector3 ToWorld(Vector3 offset)
    {
        Vector3 local = new Vector3(-offset.X, offset.Y, offset.Z);
        return Spot + Vector3.Transform(local, Rotation);
    }
}
