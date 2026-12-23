using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Showcase;

/// <summary>Somebody who goes round his places, resting at each, or sits, and the camera for which the houses open over him.</summary>
public sealed class Resident
{
    public readonly Entity Entity;
    public readonly Vector3[] Places;
    public readonly float RestSeconds;
    public readonly Entity Camera;

    /// <summary>The house whose doors he leaves open while he is about, or none.</summary>
    public readonly Entity House;
    public bool HasOpened;

    /// <summary>What he sits on from the start, or none, and whom he looks at.</summary>
    public readonly Entity Sits;
    public readonly Entity Looks;
    public bool HasSat;

    /// <summary>The place he goes to next.</summary>
    public int Next;

    /// <summary>How long he has stood where he is.</summary>
    public float Rested;

    public Resident(Entity entity, Vector3[] places, float restSeconds, Entity camera, Entity house, Entity sits, Entity looks)
    {
        Entity = entity;
        Places = places;
        RestSeconds = restSeconds;
        Camera = camera;
        House = house;
        Sits = sits;
        Looks = looks;
        Rested = restSeconds;
    }
}
