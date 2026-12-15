using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Framework.Gameplay.Animation.Tests.Timelines;

/// <summary>
/// A place finder for the tests, as an extension writes one: finds <see cref="Seat"/> on anything, at the height of its timeline's
/// <c>seat</c> block above the thing's origin, and, when told to, a better <c>Reach</c> at <see cref="ReachHeight"/> above it.
/// </summary>
internal sealed class SeatFinder : PlaceFinder
{
    public const string Seat = "Seat";

    private readonly TransformManager _transforms;

    public SeatFinder(TransformManager transforms, float reachHeight = -1)
    {
        _transforms = transforms;
        ReachHeight = reachHeight;
    }

    /// <summary>How high above the thing it finds Reach; below zero it leaves Reach to the next.</summary>
    public float ReachHeight { get; }

    public List<PlaceAsk> Asked { get; } = [];

    public override bool Knows(string name) => name == Seat;

    public override bool TryFind(in PlaceAsk ask, out AnimationTarget place)
    {
        Asked.Add(ask);
        place = default;
        float height;
        if (ask.Name == Seat)
        {
            height = SeatBlock.DefaultHeight;
            if (ask.Timeline?.FindBlock(SeatBlock.Name) is SeatBlock seat)
            {
                height = seat.Height;
            }
        }
        else if (ask.Name == TimelinePlace.Reach && ReachHeight >= 0)
        {
            height = ReachHeight;
        }
        else
        {
            return false;
        }

        Vector3 origin = _transforms.GetWorldPosition(ask.Entity);
        place = new AnimationTarget(origin + new Vector3(0, height, 0), Quaternion.Identity, true, 1);
        return true;
    }
}

/// <summary>A timeline block for the tests: <c>"seat": { "binding": "Door", "height": 0.45 }</c>, which must not seat the player on itself.</summary>
internal sealed class SeatBlock : TimelineBlock
{
    public const string Name = "seat";

    public const float DefaultHeight = 0.5f;

    public string Binding = "";

    public float Height = DefaultHeight;

    public override void Read(JsonElement data, AnimationReader reader)
    {
        Binding = reader.ReadString(data, "binding", Binding);
        Height = reader.ReadFloat(data, "height", Height);
    }

    public override void Check(Timeline timeline, List<TimelineProblem> problems)
    {
        if (Binding.Length > 0 && timeline.FindBinding(Binding) == timeline.Player)
        {
            problems.Add(new TimelineProblem("Its seat is its player."));
        }
    }

    public static TimelineBlock Create() => new SeatBlock();
}
