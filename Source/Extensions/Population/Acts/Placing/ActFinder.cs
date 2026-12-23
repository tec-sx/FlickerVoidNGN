using System;
using System.Numerics;
using Straylight.Extensions.Acts.Files;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Timelines;

namespace Straylight.Extensions.Acts.Placing;

/// <summary>Finds for timelines the places of the acts that take place: <c>Mark</c>, where a role stands, and on the spot the points where hands meet, by their names.</summary>
internal sealed class ActFinder : PlaceFinder
{
    public const string Mark = "Mark";

    private readonly ActRun[] _runs;

    public ActFinder(ActRun[] runs)
    {
        _runs = runs;
    }

    public override bool Knows(string name)
    {
        if (name == Mark)
        {
            return true;
        }

        for (int i = 0; i < _runs.Length; i++)
        {
            if (_runs[i].Id != 0 && _runs[i].Version.FindMeet(name) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    public override bool TryFind(in PlaceAsk ask, out AnimationTarget place)
    {
        place = default;
        for (int i = 0; i < _runs.Length; i++)
        {
            ActRun run = _runs[i];
            if (run.Id == 0)
            {
                continue;
            }

            if (run.Spot == ask.Entity)
            {
                int meet = run.Version.FindMeet(ask.Name);
                if (meet < 0)
                {
                    return false;
                }

                place = new AnimationTarget(run.Layout.GetMeet(meet), run.Layout.Rotation, true, 1);
                return true;
            }

            if (ask.Name == Mark && run.All.IndexOf(ask.Entity) >= 0)
            {
                int role = run.FindRole(ask.Entity);
                Quaternion facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, run.Layout.GetFacing(role));
                place = new AnimationTarget(run.Layout.GetMark(role), facing, true, 1);
                return true;
            }
        }

        return false;
    }
}
