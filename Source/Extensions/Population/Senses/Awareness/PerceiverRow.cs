using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>What the senses keep of a perceiver beside its records, all read together in its turn of the pass.</summary>
internal struct PerceiverRow
{
    public SensesDescription Description;
    public float SightAcuity;
    public float HearingAcuity;
    public int Records;

    // The subject and stage its tree and head were told of.
    public Entity TopSubject;
    public AwarenessType TopStage;
    public bool HasTop;
    public bool IsWatching;

    // What drowns the sounds at its ears, and when that is looked up again.
    public float Floor;
    public double NextFloor;

    public double NextSmell;

    // Whom it is telling of what, and for how long yet.
    public double NextTell;
    public Entity TellTo;
    public Entity TellSubject;
    public float TellLeft;

    // The places it was given to search round one centre.
    public int Searched;
    public Vector3 SearchCentre;
    public bool SearchEnded;
}
