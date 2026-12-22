using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Extensions.Gameplay.Character.Stances;

/// <summary>
/// A timeline's <c>stance</c> block, where its player stands before it plays: in front of a place, at the distance the limb it
/// reaches with reaches it, or at a distance given for a player without one.
/// </summary>
public sealed class TimelineStance : TimelineBlock
{
    public const string Name = "stance";

    /// <summary>Metres to stand from the place for a player without a limb when neither the stance nor its caller says.</summary>
    public const float DefaultDistance = 1;

    /// <summary>The place it stands before, as <c>Door · Reach</c>.</summary>
    public TimelinePlace At = new TimelinePlace();

    /// <summary>The limb that reaches the place, in the character file (<c>Foreleg.Right</c>); empty for none.</summary>
    public string Limb = "";

    /// <summary>Metres to stand from the place without a limb; zero takes <see cref="DefaultDistance"/>.</summary>
    public float Distance;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public override void Read(JsonElement data, AnimationReader reader)
    {
        At = reader.ReadObject(data, "at", At);
        Limb = reader.ReadString(data, "limb", Limb);
        Distance = reader.ReadFloat(data, "distance", Distance, 0, 100);
    }

    /// <summary>Throws for a stance at a binding the timeline doesn't name, and tells of one that stands its player before itself.</summary>
    public override void Check(Timeline timeline, List<TimelineProblem> problems)
    {
        int binding = timeline.FindBinding(At.Binding);
        if (binding < 0)
        {
            throw new InvalidDataException("The timeline " + timeline.Name + " binds to " + At.Binding + ", which it doesn't name among its bindings.");
        }

        if (binding == timeline.Player)
        {
            problems.Add(new TimelineProblem("Its stance stands its player before itself."));
        }
    }

    public static TimelineBlock Create()
    {
        return new TimelineStance();
    }
}
