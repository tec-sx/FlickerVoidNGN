using System;
using System.Numerics;

namespace Straylight.Extensions.Foliage.Growing;

/// <summary>
/// One plant grown: its branches as rings, and its leaves as clumps in the order of their rank, so the first of them are always an
/// even share of the crown. Used again for the next plant, so it allocates only while it grows larger. Pattern: data-oriented table.
/// </summary>
internal sealed class PlantSkeleton
{
    public int RingCount;
    public Vector3[] RingPosition = new Vector3[256];
    public Quaternion[] RingTurn = new Quaternion[256];
    public float[] RingRadius = new float[256];

    public int BranchCount;
    public int[] BranchFirstRing = new int[64];
    public int[] BranchRings = new int[64];
    public int[] BranchOrder = new int[64];
    public float[] BranchLength = new float[64];

    /// <summary>The first-order branch it grows from, or -1 for the trunk.</summary>
    public int[] BranchLimb = new int[64];

    /// <summary>How far it follows the wind at its foot and at its tip, and its place in the swing.</summary>
    public float[] BranchFootWeight = new float[64];
    public float[] BranchTipWeight = new float[64];
    public float[] BranchPhase = new float[64];

    public int ClumpCount;
    public Vector3[] ClumpCenter = new Vector3[64];
    public Vector3[] ClumpNormal = new Vector3[64];
    public float[] ClumpSide = new float[64];
    public float[] ClumpShade = new float[64];
    public float[] ClumpWeight = new float[64];
    public float[] ClumpPhase = new float[64];
    public byte[] ClumpTile = new byte[64];

    /// <summary>The first of the clumps that are blossom; the rest are leaves.</summary>
    public int BlossomCount;

    /// <summary>The balls the crown is laid in as: their middles and half their sizes each way.</summary>
    public int MassCount;
    public readonly Vector3[] MassCenter = new Vector3[42];
    public readonly Vector3[] MassHalf = new Vector3[42];

    public void Clear()
    {
        RingCount = 0;
        BranchCount = 0;
        ClumpCount = 0;
        BlossomCount = 0;
        MassCount = 0;
    }

    public int AddBranch(int order, int limb, float length, float footWeight, float tipWeight, float phase)
    {
        if (BranchCount == BranchFirstRing.Length)
        {
            int capacity = BranchCount * 2;
            Array.Resize(ref BranchFirstRing, capacity);
            Array.Resize(ref BranchRings, capacity);
            Array.Resize(ref BranchOrder, capacity);
            Array.Resize(ref BranchLength, capacity);
            Array.Resize(ref BranchLimb, capacity);
            Array.Resize(ref BranchFootWeight, capacity);
            Array.Resize(ref BranchTipWeight, capacity);
            Array.Resize(ref BranchPhase, capacity);
        }

        int branch = BranchCount;
        BranchCount++;
        BranchFirstRing[branch] = RingCount;
        BranchRings[branch] = 0;
        BranchOrder[branch] = order;
        BranchLength[branch] = length;
        BranchLimb[branch] = limb;
        BranchFootWeight[branch] = footWeight;
        BranchTipWeight[branch] = tipWeight;
        BranchPhase[branch] = phase;
        return branch;
    }

    public void AddRing(int branch, Vector3 position, Quaternion turn, float radius)
    {
        if (RingCount == RingPosition.Length)
        {
            int capacity = RingCount * 2;
            Array.Resize(ref RingPosition, capacity);
            Array.Resize(ref RingTurn, capacity);
            Array.Resize(ref RingRadius, capacity);
        }

        RingPosition[RingCount] = position;
        RingTurn[RingCount] = turn;
        RingRadius[RingCount] = radius;
        RingCount++;
        BranchRings[branch]++;
    }

    public void HoldClumps(int count)
    {
        if (count <= ClumpCenter.Length)
        {
            return;
        }

        Array.Resize(ref ClumpCenter, count);
        Array.Resize(ref ClumpNormal, count);
        Array.Resize(ref ClumpSide, count);
        Array.Resize(ref ClumpShade, count);
        Array.Resize(ref ClumpWeight, count);
        Array.Resize(ref ClumpPhase, count);
        Array.Resize(ref ClumpTile, count);
    }

    /// <summary>Where a branch is at a share of its length, how it is turned there and how thick it is.</summary>
    public void Follow(int branch, float share, out Vector3 position, out Quaternion turn, out float radius)
    {
        int last = BranchRings[branch] - 1;
        float at = Math.Clamp(share, 0, 1) * last;
        int section = Math.Min((int)at, last - 1);
        float between = at - section;
        int ring = BranchFirstRing[branch] + section;
        position = Vector3.Lerp(RingPosition[ring], RingPosition[ring + 1], between);
        turn = Quaternion.Slerp(RingTurn[ring], RingTurn[ring + 1], between);
        radius = float.Lerp(RingRadius[ring], RingRadius[ring + 1], between);
    }
}
