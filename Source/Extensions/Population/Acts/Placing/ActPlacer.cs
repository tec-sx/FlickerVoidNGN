using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Character.Stances;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Acts.Placing;

/// <summary>
/// Lays out a version of an act for the people there: the spot, turned to the picture, a mark for each of them, moved so that their
/// hands reach what they reach for, and the points where hands meet at the height that suits the bodies.
/// </summary>
internal sealed class ActPlacer
{
    private const float Near = 1e-3f;

    // How far over and under a mark its ground is looked for where no ways are worked out.
    private const float GroundRange = 1;

    private readonly Game _game;
    private readonly StanceFinder _stances;

    public ActPlacer(Game game, StanceFinder stances)
    {
        _game = game;
        _stances = stances;
    }

    /// <summary>
    /// Lays the version out; <paramref name="turned"/> turns a spot nobody keeps to the picture, as far as the file lets it, and
    /// <paramref name="quarters"/> one at a thing about it.
    /// </summary>
    public void Place(ActFile file, ActVersion version, ReadOnlySpan<Entity> cast, bool turned, int quarters, ActLayout layout)
    {
        layout.Turned = quarters * MathF.PI / 2;
        FindSpot(file, version, cast, turned, layout);
        Lay(file, version, cast, layout);
    }

    /// <summary>Lays the marks and the points where hands meet out from the spot of the layout.</summary>
    public void Lay(ActFile file, ActVersion version, ReadOnlySpan<Entity> cast, ActLayout layout)
    {
        for (int i = 0; i < version.Meets.Length && i < ActLayout.MostMeets; i++)
        {
            ActMeet meet = version.Meets[i];
            float height = meet.Height + FindJointHeight(meet, cast);
            Vector3 point = new Vector3(meet.At.X, height, meet.At.Y);
            if (meet.On >= 0)
            {
                // Where it is once the thing is carried, for a mark that is fitted to it.
                ActMark carried = version.Marks[meet.On];
                point += new Vector3(carried.At.X, carried.Height, carried.At.Y);
            }

            layout.SetMeet(i, point);
        }

        for (int role = 0; role < file.Roles.Length; role++)
        {
            ActMark mark = version.Marks[role];
            if (!mark.IsSet)
            {
                continue;
            }

            // An empty role's mark is laid for whoever joins.
            if (mark.Stays && !cast[role].IsNone)
            {
                Vector3 place = GetGround(cast[role]);
                float yaw = GetYaw(cast[role]);
                layout.SetMarkAt(role, place, yaw);
                continue;
            }

            float facing = mark.Facing;
            if (file.Roles[role].IsThing)
            {
                facing -= layout.Turned;
            }

            layout.SetMark(role, new Vector3(mark.At.X, mark.Height, mark.At.Y), facing);
            if (mark.FitLimb.Length > 0 && !cast[role].IsNone)
            {
                Fit(in mark, role, cast[role], layout);
            }
        }

        Close(version, cast, layout);
    }

    /// <summary>Lays those of the ring who are there evenly on it, facing in, the first where a ring of any number has it.</summary>
    public static void Close(ActVersion version, ReadOnlySpan<Entity> cast, ActLayout layout)
    {
        int count = 0;
        for (int i = 0; i < version.Ring.Length; i++)
        {
            if (!cast[version.Ring[i]].IsNone)
            {
                count++;
            }
        }

        int at = 0;
        for (int i = 0; i < version.Ring.Length; i++)
        {
            int role = version.Ring[i];
            if (cast[role].IsNone)
            {
                continue;
            }

            float angle = MathF.PI + (MathF.Tau * at / count);
            float right = MathF.Sin(angle) * version.RingRadius;
            float ahead = MathF.Cos(angle) * version.RingRadius;
            float facing = MathF.Atan2(right, -ahead);
            layout.SetMark(role, new Vector3(right, 0, ahead), facing);
            at++;
        }
    }

    /// <summary>Where they stand, on the ground.</summary>
    public Vector3 GetGround(Entity who)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(who))
        {
            return movers.GetGround(who);
        }

        return _game.Transforms.GetWorldPosition(who);
    }

    /// <summary>What is under the mark where no ways are worked out, as in a tool; false for nothing.</summary>
    public bool TryFindGround(Vector3 mark, out Vector3 ground)
    {
        ground = mark;
        Ray down = new Ray(mark + new Vector3(0, GroundRange, 0), -Vector3.UnitY);
        RayHit hit;
        if (!_game.Physics.Raycast(in down, 2 * GroundRange, LayerMask.Of(PhysicsLayerType.Static), out hit))
        {
            return false;
        }

        ground = hit.Point;
        return true;
    }

    public float GetYaw(Entity who)
    {
        Quaternion rotation = _game.Transforms.GetWorldRotation(who);
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, rotation);
        return MathF.Atan2(ahead.X, ahead.Z);
    }

    /// <summary>How high the joint of the body is over the ground it stands on, at rest and at the size it is drawn; false for a body without it.</summary>
    public bool TryMeasureJoint(Entity who, string joint, out float height)
    {
        height = 0;
        Skeleton? skeleton = _game.Animation.Animators.GetSkeleton(who);
        if (skeleton is null)
        {
            return false;
        }

        int found = skeleton.Find(joint);
        if (found < 0)
        {
            return false;
        }

        height = GetLift(who) + (skeleton.ModelRestPose[found].Translation.Y * _game.Transforms.GetLocal(who).Scale.Y);
        return true;
    }

    /// <summary>How tall the body is, by its highest joint at rest and at the size it is drawn; false for one whose actor is not known.</summary>
    public bool TryMeasureHeight(Entity who, out float height)
    {
        height = 0;
        Skeleton? skeleton = _game.Animation.Animators.GetSkeleton(who);
        if (skeleton is null)
        {
            return false;
        }

        float highest = 0;
        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        for (int i = 0; i < rest.Length; i++)
        {
            highest = MathF.Max(highest, rest[i].Translation.Y);
        }

        height = GetLift(who) + (highest * _game.Transforms.GetLocal(who).Scale.Y);
        return true;
    }

    private void FindSpot(ActFile file, ActVersion version, ReadOnlySpan<Entity> cast, bool turned, ActLayout layout)
    {
        int at = file.Spot.At;
        Vector3 first = GetGround(cast[0]);
        Vector3 second = GetGround(cast[1]);
        Vector3 way = second - first;
        way.Y = 0;
        float yaw = GetYaw(cast[0]);
        if (way.LengthSquared() > Near)
        {
            yaw = MathF.Atan2(way.X, way.Z);
        }

        if (at >= 0 && file.Roles[at].IsThing)
        {
            AnimationTarget place;
            if (_game.Animation.Timelines.TryPlace(cast[at], file.Spot.Place, out place))
            {
                Vector3 ahead = Vector3.Transform(Vector3.UnitZ, place.Rotation);
                layout.Spot = place.Position;
                layout.Yaw = MathF.Atan2(ahead.X, ahead.Z);
            }
            else
            {
                layout.Spot = _game.Transforms.GetWorldPosition(cast[at]);
                layout.Yaw = GetYaw(cast[at]);
            }

            layout.Yaw += layout.Turned;
            return;
        }

        bool stays = at >= 0 && version.Marks[at].Stays;
        if (stays)
        {
            layout.Spot = GetGround(cast[at]);
            layout.Yaw = GetYaw(cast[at]);
            return;
        }

        if (turned)
        {
            yaw = TurnToPicture(yaw, file.Spot.TurnToPicture);
        }

        layout.Yaw = yaw;
        layout.Spot = (first + second) / 2;
        if (at >= 0)
        {
            // The spot lies so that who stays put is on their mark already.
            Vector2 offset = version.Marks[at].At;
            layout.Spot = Vector3.Zero;
            layout.SetMark(at, new Vector3(offset.X, 0, offset.Y), 0);
            layout.Spot = GetGround(cast[at]) - layout.GetMark(at);
        }
    }

    // The way that lies across the picture, or as near to it as it may turn, by the shorter turn.
    private float TurnToPicture(float yaw, float degrees)
    {
        if (degrees <= 0 || _game.Direction is null || !_game.Direction.HasPicture)
        {
            return yaw;
        }

        // A camera looks along its -Z, which the third column of its view matrix has the other way round.
        Matrix4x4 view = _game.Direction.Picture.View;
        float into = MathF.Atan2(-view.M13, -view.M33);
        float off = MathF.IEEERemainder(yaw - into, MathF.Tau);
        float wanted = MathF.PI / 2;
        if (off < 0)
        {
            wanted = -wanted;
        }

        float most = float.DegreesToRadians(degrees);
        return yaw + Math.Clamp(wanted - off, -most, most);
    }

    private void Fit(in ActMark mark, int role, Entity who, ActLayout layout)
    {
        StanceBody body;
        if (!_stances.TryMeasure(who, mark.FitLimb, out body) || !body.HasLimb)
        {
            return;
        }

        Vector3 lift = new Vector3(0, GetLift(who), 0);
        Vector3 from = layout.GetMark(role) + lift;
        StanceTarget target = new StanceTarget();
        target.Reach = layout.GetMeet(mark.FitMeet);
        Vector3 away = from - layout.Spot;
        Stance stance = StanceSolver.Solve(in body, in target, from, away, body.Limb);
        layout.SetMarkAt(role, stance.Position - lift, layout.GetFacing(role));
    }

    private float FindJointHeight(ActMeet meet, ReadOnlySpan<Entity> cast)
    {
        float sum = 0;
        int count = 0;
        for (int i = 0; i < meet.Of.Length; i++)
        {
            float height;
            if (!cast[meet.Of[i]].IsNone && TryMeasureJoint(cast[meet.Of[i]], meet.Joint, out height))
            {
                sum += height;
                count++;
            }
        }

        if (count == 0)
        {
            return 0;
        }

        return sum / count;
    }

    /// <summary>How far their place is over the ground under their feet: half their height for one placed at their middle.</summary>
    public float GetLift(Entity who)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (!movers.Has(who))
        {
            return 0;
        }

        return movers.GetDescription(who).GroundOffset + movers.GetLift(who);
    }
}
