using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Seats;

/// <summary>
/// Who sits on what. Somebody sent to a seat holds it from then on, walks to it, turns, sits down, and gets up when told to go
/// anywhere. Their body stays in the world, so they are pointed at and talked to as before; what they sit on stands firm meanwhile.
/// The seat gives the place and their own size the rest: hips on it, back against its rest, feet on the ground, hands on the knees,
/// by the limbs of their character file. A seat goes by its number among the helpers of its prop's file. Pattern: data-oriented table.
/// </summary>
public sealed class PropSeats
{
    /// <summary>How long sitting down and getting up take, in seconds.</summary>
    public const float SitSeconds = 1.1f;

    private const string LeftArm = "Arm.Left";
    private const string RightArm = "Arm.Right";

    // A search looks at so many props with a free seat, the nearest, and tries so many seats before it says there is none.
    private const int MostAround = 128;
    private const int MostTries = 4;

    // How far a seat may be from its prop's origin.
    private const float SeatReach = 1.5f;

    // Another storey is further than it looks.
    private const float ClimbCost = 3;

    // A place to stand is so far from the seat's edge, and may lie so far from where it is looked for.
    private const float StandRoom = 0.34f;
    private const float StandSlack = 0.25f;

    // Who comes no nearer than this found no way.
    private const float Arrived = 0.3f;

    // A walk may take so long before the seat is another's.
    private const double WalkSeconds = 30;
    private const float WalkSlack = 4;

    // Hips that move less than this, in metres, on a seat that stands still leave everything as it is.
    private const float Settled = 0.001f;

    // A prop that lies on its side or flies is no seat.
    private const float Upright = 0.94f;
    private const float Still = 0.2f;

    private readonly Game _game;
    private readonly PropTable _props;
    private readonly ClaimTable _claims = new ClaimTable();
    private readonly EntityMap _map = new EntityMap(16);
    private readonly ProximityGrid _grid;
    private Sitter[] _sitters;
    private double _gridTime = -1;

    internal PropSeats(Game game, PropTable props)
    {
        _game = game;
        _props = props;
        _sitters = new Sitter[_map.Capacity];
        _grid = new ProximityGrid(game.Transforms, game.Tags, ProximityGrid.DefaultCellSize);
    }

    /// <summary>Everybody who sits, gets up or is on the way to a seat.</summary>
    public ReadOnlySpan<Entity> Sitters
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>The free seat of the prop nearest to the point, or -1; one that is broken, burning, held or lies on its side has none.</summary>
    public int FindFreeSeat(Entity prop, Vector3 near, Entity who)
    {
        int best = -1;
        float nearest = float.MaxValue;
        if (!IsUsable(prop) || !IsSteady(prop))
        {
            return best;
        }

        PropHelper[] helpers = _props.GetFile(prop).Helpers;
        for (int i = 0; i < helpers.Length; i++)
        {
            if (!IsFree(prop, i, who))
            {
                continue;
            }

            Vector3 seat;
            GetSeat(prop, i, out seat, out _);
            float distance = Vector3.DistanceSquared(seat, near);
            if (distance < nearest)
            {
                nearest = distance;
                best = i;
            }
        }

        return best;
    }

    /// <summary>Whether it is a seat nobody but <paramref name="who"/> sits on or is on the way to.</summary>
    public bool IsFree(Entity prop, int seat, Entity who)
    {
        PropHelper[] helpers = _props.GetFile(prop).Helpers;
        return (uint)seat < (uint)helpers.Length && helpers[seat].Type == PropHelperType.Seat && _claims.IsFree(prop, seat, who, Now);
    }

    /// <summary>
    /// The nearest free seat within the radius, of the props that carry the tag or of any for <see cref="Tag.None"/>, that somebody can
    /// stand before; one who has a seat finds that. Only the props around with a seat free are looked at, so many may ask in one frame.
    /// </summary>
    public bool TryFindSeat(Vector3 near, float radius, Entity who, Tag kind, out Entity prop, out int seat)
    {
        if (TryFindSeatOf(who, out prop, out seat))
        {
            return true;
        }

        if (_gridTime != Now)
        {
            _gridTime = Now;
            _grid.Update();
        }

        Span<Entity> around = stackalloc Entity[MostAround];
        int count = _grid.FindNear(near, radius, Tag.None, around);
        while (count == around.Length && radius > 1)
        {
            radius *= 0.6f;
            count = _grid.FindNear(near, radius, Tag.None, around);
        }

        float tried = -1;
        for (int i = 0; i < MostTries; i++)
        {
            ReadOnlySpan<Entity> found = around.Slice(0, count);
            if (!FindNext(found, near, who, kind, ref tried, out prop, out seat))
            {
                return false;
            }

            if (TryFindStand(prop, seat, out _))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Holds the seat for them and sends them there to sit; false when it is not free, or nobody can stand before it.</summary>
    public bool Send(Entity who, Entity prop, int seat, bool run)
    {
        Sitter sitter;
        if (TryGet(who, out sitter) && sitter.Prop == prop && sitter.Seat == seat)
        {
            SetState(who, sitter.State == SeatStateType.Rising ? SeatStateType.Seated : sitter.State);
            return true;
        }

        Vector3 stand;
        if (!_game.Transforms.Has(who) || !IsUsable(prop) || !IsSteady(prop) || !IsFree(prop, seat, who) || !TryFindStand(prop, seat, out stand))
        {
            return false;
        }

        MoverTable movers = _game.Navigation.Movers;
        if (!movers.Has(who))
        {
            return Seat(who, prop, seat);
        }

        // One who sits elsewhere is stood up at once: they were sent, not asked.
        Release(who);
        float distance = Vector3.Distance(movers.GetGround(who), stand);
        float speed = MathF.Max(movers.GetDescription(who).Speed, 0.1f);
        double until = Now + WalkSeconds + (WalkSlack * distance / speed);
        Take(who, prop, seat, until);
        ref Sitter coming = ref _sitters[_map.GetRow(who)];
        coming.State = SeatStateType.Coming;
        coming.Stand = stand;
        movers.MoveTo(who, stand, run);
        return true;
    }

    /// <summary>Has them sit there at once, wherever they were; false when it is not free.</summary>
    public bool Seat(Entity who, Entity prop, int seat)
    {
        if (!_game.Transforms.Has(who) || !IsUsable(prop) || !IsFree(prop, seat, who))
        {
            return false;
        }

        Release(who);
        Vector3 stand;
        Vector3 place;
        float yaw;
        GetSeat(prop, seat, out place, out yaw);
        if (!TryFindStand(prop, seat, out stand))
        {
            stand = place;
            stand.Y = _game.Transforms.GetWorldPosition(prop).Y;
        }

        Take(who, prop, seat, ClaimTable.Forever);
        PutAt(who, stand, yaw);
        ref Sitter sitter = ref _sitters[_map.GetRow(who)];
        sitter.Stand = stand;
        sitter.Share = 1;
        SitDown(who, ref sitter);
        sitter.StandYaw = yaw;
        Place(who, ref sitter);
        return true;
    }

    /// <summary>Has them get up, or give up the seat they were on the way to; false for one who has none.</summary>
    public bool Leave(Entity who)
    {
        Sitter sitter;
        if (!TryGet(who, out sitter))
        {
            return false;
        }

        if (sitter.State != SeatStateType.Coming)
        {
            SetState(who, SeatStateType.Rising);
            return true;
        }

        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(who) && movers.GetDestination(who) == sitter.Stand)
        {
            movers.Stop(who);
        }

        Release(who);
        return true;
    }

    public SeatStateType GetState(Entity who)
    {
        Sitter sitter;
        TryGet(who, out sitter);
        return sitter.State;
    }

    /// <summary>Who sits there, gets up from it or is on the way to it; none when it is free.</summary>
    public Entity GetHolder(Entity prop, int seat)
    {
        return _claims.GetHolder(prop, seat, Now);
    }

    /// <summary>The seat they have; false for one who has none.</summary>
    public bool TryFindSeatOf(Entity who, out Entity prop, out int seat)
    {
        Sitter sitter;
        bool has = TryGet(who, out sitter);
        prop = sitter.Prop;
        seat = has ? sitter.Seat : -1;
        return has;
    }

    /// <summary>After the prop came, took another file, or a seat of it was taken or given up: it is looked for while it has a free one.</summary>
    internal void Follow(Entity prop)
    {
        PropHelper[] helpers = _props.GetFile(prop).Helpers;
        bool isTaken = false;
        bool isFree = false;
        for (int i = 0; i < helpers.Length; i++)
        {
            if (helpers[i].Type == PropHelperType.Seat)
            {
                Entity holder = _claims.GetHolder(prop, i, Now);
                isFree |= holder.IsNone;
                isTaken |= !holder.IsNone;
            }
        }

        _props.SetFirm(prop, isTaken);
        if (!isFree)
        {
            _grid.Untrack(prop);
        }
        else if (!_grid.IsTracked(prop))
        {
            _grid.Track(prop, Tag.None);
            _gridTime = -1;
        }
    }

    internal void Forget(Entity prop)
    {
        _grid.Untrack(prop);
    }

    /// <summary>Stands everybody up where they stood before they sat, as a save is laid back.</summary>
    internal void Clear()
    {
        for (int i = _map.Count - 1; i >= 0; i--)
        {
            Entity who = _map.GetEntity(i);
            Release(who);
        }
    }

    /// <summary>Has them give their seat up at once: one who sat is on their feet, with what they were told to do next.</summary>
    internal void Release(Entity who)
    {
        int row = _map.GetRow(who);
        if (row < 0)
        {
            return;
        }

        Sitter sitter = _sitters[row];
        _claims.Release(who);
        int gap;
        int moved;
        _map.Remove(who, out gap, out moved);
        _sitters[gap] = _sitters[moved];
        if (_props.Has(sitter.Prop))
        {
            Follow(sitter.Prop);
        }

        if (sitter.State == SeatStateType.Coming || !_game.Entities.IsAlive(who))
        {
            return;
        }

        StopPosing(who, in sitter);
        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(who) && movers.GetState(who) == MoverStateType.Off)
        {
            movers.Carry(who, sitter.Stand, sitter.StandYaw);
            movers.PutDown(who);
        }
    }

    /// <summary>After everybody moved and before they are posed.</summary>
    internal void Update(float seconds)
    {
        for (int i = _map.Count - 1; i >= 0; i--)
        {
            Entity who = _map.GetEntity(i);
            ref Sitter sitter = ref _sitters[i];
            if (_claims.GetHolder(sitter.Prop, sitter.Seat, Now) != who)
            {
                Release(who);
            }
            else if (sitter.State == SeatStateType.Coming)
            {
                Come(who, ref sitter);
            }
            else
            {
                Settle(who, ref sitter, seconds);
            }
        }
    }

    private double Now
    {
        get
        {
            return _props.Contacts.Now;
        }
    }

    // Sits them down once they stand before the seat; one told to go elsewhere, or who found no way, gives it up.
    private void Come(Entity who, ref Sitter sitter)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (!movers.Has(who) || !IsUsable(sitter.Prop) || !IsSeat(in sitter))
        {
            Leave(who);
            return;
        }

        if (movers.IsUnderway(who) && movers.GetDestination(who) == sitter.Stand)
        {
            return;
        }

        Vector3 feet = movers.GetGround(who);
        if (movers.GetState(who) != MoverStateType.Idle || Vector3.Distance(feet, sitter.Stand) > Arrived)
        {
            Release(who);
            return;
        }

        sitter.Stand = feet;
        _claims.Take(sitter.Prop, sitter.Seat, who, Now, ClaimTable.Forever);
        SitDown(who, ref sitter);
    }

    private void SitDown(Entity who, ref Sitter sitter)
    {
        Quaternion rotation = _game.Transforms.GetWorldRotation(who);
        sitter.StandYaw = YawOf(rotation);
        sitter.State = SeatStateType.Seated;
        sitter.Body = SeatedBody.Of(0.9f);
        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(who))
        {
            MoverDescription description = movers.GetDescription(who);
            if (description.GroundOffset > 0)
            {
                sitter.Body = SeatedBody.Of(description.GroundOffset);
            }

            movers.MoveOff(who, sitter.Stand, sitter.Stand);
        }

        if (_game.Animation.Animators.Has(who))
        {
            _game.Animation.Animators.SetParameter(who, sitter.Parameter, 1);
        }

        _props.Tell(PropEventType.Sat, sitter.Prop, who, sitter.Seat, 0);
    }

    // Down onto the seat or up from it, a step each frame, and seated as they are while they sit.
    private void Settle(Entity who, ref Sitter sitter, float seconds)
    {
        MoverTable movers = _game.Navigation.Movers;
        bool isCarried = movers.Has(who);
        if (isCarried && movers.GetState(who) != MoverStateType.Off)
        {
            // Somebody put them elsewhere.
            sitter.State = SeatStateType.Coming;
            StopPosing(who, in sitter);
            Release(who);
            return;
        }

        bool hasSeat = IsUsable(sitter.Prop) && IsSeat(in sitter);
        if (!hasSeat || (isCarried && movers.WantsOn(who)))
        {
            SetState(who, SeatStateType.Rising);
        }

        float step = seconds / SitSeconds;
        if (sitter.State == SeatStateType.Seated)
        {
            sitter.Share = MathF.Min(sitter.Share + step, 1);
        }
        else
        {
            sitter.Share -= step;
        }

        if (sitter.Share >= 1)
        {
            // They get up looking the way they sat.
            sitter.StandYaw = sitter.SitYaw;
        }

        if (sitter.Share > 0)
        {
            Place(who, ref sitter);
            return;
        }

        Entity prop = sitter.Prop;
        int seat = sitter.Seat;
        Release(who);
        if (_props.Has(prop))
        {
            _props.Tell(PropEventType.Stood, prop, who, seat, 0);
        }
    }

    // Turned first, then lowered: hips on the seat, and the limbs reach for their places as the share grows.
    private void Place(Entity who, ref Sitter sitter)
    {
        Vector3 hips = MeasureHips(who, ref sitter);
        Vector3 seat = sitter.SeatPlace;
        float sitYaw = sitter.SitYaw;
        bool hasSeat = _props.Has(sitter.Prop) && IsSeat(in sitter);
        if (hasSeat)
        {
            GetSeat(sitter.Prop, sitter.Seat, out seat, out sitYaw);
        }

        bool isSame = seat == sitter.SeatPlace && sitYaw == sitter.SitYaw && Vector3.DistanceSquared(hips, sitter.Hips) < Settled * Settled;
        if (sitter.IsSettled && isSame && sitter.Share >= 1)
        {
            return;
        }

        sitter.IsSettled = sitter.Share >= 1;
        sitter.SeatPlace = seat;
        sitter.SitYaw = sitYaw;
        sitter.Hips = hips;
        float floor = sitter.Stand.Y;
        if (hasSeat)
        {
            Vector3 way = new Vector3(MathF.Sin(sitter.SitYaw), 0, MathF.Cos(sitter.SitYaw));
            seat += (way * sitter.Body.Back) + new Vector3(0, sitter.Body.Seat, 0);
        }

        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, sitter.SitYaw);
        Vector3 offset = Vector3.Transform(hips, turned);
        if (hasSeat)
        {
            sitter.Sit = seat - offset;
        }

        float turning = Smooth(sitter.Share / 0.5f);
        float lowering = Smooth((sitter.Share - 0.3f) / 0.7f);
        float yaw = sitter.StandYaw + (MathF.IEEERemainder(sitter.SitYaw - sitter.StandYaw, MathF.Tau) * turning);
        Vector3 feet = Vector3.Lerp(sitter.Stand, sitter.Sit, lowering);
        PutAt(who, feet, yaw);
        AnimatorTable animators = _game.Animation.Animators;
        if (!sitter.Body.HasLegs || !animators.Has(who))
        {
            return;
        }

        Quaternion facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        Vector3 middle = feet + Vector3.Transform(hips, facing);
        SetLimbs(who, in sitter.Body, middle, facing, floor, lowering);
    }

    private void SetLimbs(Entity who, in SeatedBody body, Vector3 hips, Quaternion facing, float floor, float weight)
    {
        // Nobody sits with both feet side by side: one is a little ahead, by who they are.
        float uneven = 0.04f * body.Size;
        if ((who.Index & 1) == 0)
        {
            uneven = -uneven;
        }

        float height = MathF.Max(hips.Y - floor - body.Ankle, 0.05f);
        SeatedLeg left = SeatedLeg.Find(body.Thigh, body.Calf, height, uneven);
        SeatedLeg right = SeatedLeg.Find(body.Thigh, body.Calf, height, -uneven);
        SetLimb(who, SeatedBody.LeftLeg, hips, facing, body.Half, left.Foot, body.LeftFoot, weight);
        SetLimb(who, SeatedBody.RightLeg, hips, facing, -body.Half, right.Foot, body.RightFoot, weight);
        Vector2 over = new Vector2(0, body.Seat + (0.02f * body.Size));
        Vector2 leftHand = (left.Knee * 0.72f) + over;
        Vector2 rightHand = (right.Knee * 0.72f) + over;
        SetHand(who, LeftArm, hips, facing, body.Half, leftHand, weight);
        SetHand(who, RightArm, hips, facing, -body.Half, rightHand, weight);
    }

    private void SetLimb(Entity who, string limb, Vector3 hips, Quaternion facing, float side, Vector2 at, Quaternion rest, float weight)
    {
        Vector3 local = new Vector3(side, at.Y, at.X);
        Vector3 place = hips + Vector3.Transform(local, facing);
        Quaternion turn = facing * rest;
        AnimationTarget target = new AnimationTarget(place, turn, true, weight);
        _game.Animation.Animators.SetTarget(who, limb, in target);
    }

    private void SetHand(Entity who, string arm, Vector3 hips, Quaternion facing, float side, Vector2 at, float weight)
    {
        Vector3 local = new Vector3(side, at.Y, at.X);
        Vector3 place = hips + Vector3.Transform(local, facing);
        AnimationTarget target = AnimationTarget.At(place, weight);
        _game.Animation.Animators.SetTarget(who, arm, in target);
    }

    // Where the hips are over the feet, in the person's own space: as they were posed last, so a clip that sits by itself is met too.
    private Vector3 MeasureHips(Entity who, ref Sitter sitter)
    {
        AnimatorTable animators = _game.Animation.Animators;
        if (!animators.Has(who))
        {
            return new Vector3(0, sitter.Body.Hips, 0);
        }

        if (!sitter.Body.HasLegs)
        {
            ActorRig? rig = animators.GetRig(who);
            SeatedBody body;
            if (rig is null || !SeatedBody.TryMeasure(rig, _game.Transforms.GetLocal(who).Scale.Y, GetGroundOffset(who), out body))
            {
                return new Vector3(0, sitter.Body.Hips, 0);
            }

            sitter.Body = body;
        }

        ReadOnlySpan<JointTransform> pose = animators.GetModelPose(who);
        if (sitter.Body.LeftHip >= pose.Length || sitter.Body.RightHip >= pose.Length || !animators.IsPosed(who))
        {
            return new Vector3(0, sitter.Body.Hips, 0);
        }

        Vector3 middle = (pose[sitter.Body.LeftHip].Translation + pose[sitter.Body.RightHip].Translation) * (0.5f * sitter.Body.Scale);
        return new Vector3(middle.X, middle.Y + sitter.Body.Origin, middle.Z);
    }

    private float GetGroundOffset(Entity who)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (!movers.Has(who))
        {
            return 0;
        }

        return movers.GetDescription(who).GroundOffset;
    }

    private void PutAt(Entity who, Vector3 feet, float yaw)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (movers.Has(who) && movers.GetState(who) == MoverStateType.Off)
        {
            movers.Carry(who, feet, yaw);
            return;
        }

        Vector3 place = feet + new Vector3(0, GetGroundOffset(who), 0);
        Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        if (_game.Physics.HasBody(who))
        {
            _game.Physics.SetPlace(who, place, rotation);
        }

        _game.Transforms.SetWorld(who, place, rotation);
    }

    private void Take(Entity who, Entity prop, int seat, double until)
    {
        _claims.Take(prop, seat, who, Now, until);
        int row = _map.Add(who);
        if (row == _sitters.Length)
        {
            Array.Resize(ref _sitters, _map.Capacity);
        }

        Sitter sitter = default(Sitter);
        sitter.Prop = prop;
        sitter.Seat = seat;
        sitter.Parameter = _props.GetFile(prop).Helpers[seat].Parameter;
        _sitters[row] = sitter;
        Follow(prop);
    }

    private void StopPosing(Entity who, in Sitter sitter)
    {
        AnimatorTable animators = _game.Animation.Animators;
        if (animators.Has(who))
        {
            animators.ClearParameter(who, sitter.Parameter);
            animators.ClearTarget(who, SeatedBody.LeftLeg);
            animators.ClearTarget(who, SeatedBody.RightLeg);
            animators.ClearTarget(who, LeftArm);
            animators.ClearTarget(who, RightArm);
        }
    }

    // Who gets up looks for ground to stand on then: what stood about the seat may have moved.
    private void SetState(Entity who, SeatStateType state)
    {
        ref Sitter sitter = ref _sitters[_map.GetRow(who)];
        Vector3 stand;
        if (state == SeatStateType.Rising && sitter.State != state && _props.Has(sitter.Prop) && IsSeat(in sitter) && TryFindStand(sitter.Prop, sitter.Seat, out stand))
        {
            sitter.Stand = stand;
        }

        sitter.State = state;
    }

    private bool TryGet(Entity who, out Sitter sitter)
    {
        int row = _map.GetRow(who);
        if (row < 0)
        {
            sitter = default(Sitter);
            return false;
        }

        sitter = _sitters[row];
        return true;
    }

    private bool IsSeat(in Sitter sitter)
    {
        PropHelper[] helpers = _props.GetFile(sitter.Prop).Helpers;
        return sitter.Seat < helpers.Length && helpers[sitter.Seat].Type == PropHelperType.Seat;
    }

    private bool IsUsable(Entity prop)
    {
        return _props.Has(prop) && (_props.GetFlags(prop) & (PropFlags.Broken | PropFlags.Burning | PropFlags.Held)) == 0;
    }

    private bool IsSteady(Entity prop)
    {
        Vector3 up = Vector3.Transform(Vector3.UnitY, _game.Transforms.GetWorldRotation(prop));
        return up.Y > Upright && _props.GetVelocity(prop).LengthSquared() < Still * Still;
    }

    // The point of the seat the small of the back comes to, in the world, and the way one looks from it.
    private void GetSeat(Entity prop, int seat, out Vector3 place, out float yaw)
    {
        Quaternion rotation;
        _props.GetPlace(prop, seat, out place, out rotation);
        yaw = YawOf(rotation);
    }

    private bool FindNext(ReadOnlySpan<Entity> around, Vector3 near, Entity who, Tag kind, ref float tried, out Entity prop, out int seat)
    {
        prop = Entity.None;
        seat = -1;
        float best = float.MaxValue;
        for (int i = 0; i < around.Length; i++)
        {
            // One whose middle is further than the best seat so far by more than a seat can be from it has none that is nearer.
            Entity one = around[i];
            Vector3 middle = _grid.GetPosition(one) - near;
            middle.Y = 0;
            float least = middle.Length() - SeatReach;
            if (least > 0 && least * least > best)
            {
                continue;
            }

            if ((!kind.IsNone && !_game.EntityTags.Has(one, kind)) || !IsUsable(one) || !IsSteady(one))
            {
                continue;
            }

            PropHelper[] helpers = _props.GetFile(one).Helpers;
            for (int helper = 0; helper < helpers.Length; helper++)
            {
                if (!IsFree(one, helper, who))
                {
                    continue;
                }

                Vector3 place;
                GetSeat(one, helper, out place, out _);
                Vector3 way = place - near;
                way.Y *= ClimbCost;
                float distance = way.LengthSquared();
                if (distance > tried && distance < best)
                {
                    best = distance;
                    prop = one;
                    seat = helper;
                }
            }
        }

        tried = best;
        return seat >= 0;
    }

    // Before the seat, else at its sides, else behind it: ground one can stand on, as under a table there is none.
    private bool TryFindStand(Entity prop, int seat, out Vector3 stand)
    {
        Vector3 place;
        float yaw;
        GetSeat(prop, seat, out place, out yaw);
        Bounds box = _props.GetBounds(prop);
        Vector3 ahead = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
        Vector3 side = new Vector3(ahead.Z, 0, -ahead.X);
        Vector3 foot = _game.Transforms.GetWorldPosition(prop);
        place.Y = foot.Y;
        float depth = (2 * MathF.Min(box.Extents.X, box.Extents.Z)) + StandRoom;
        float width = box.Extents.X + StandRoom;
        Vector3 beside = foot + (ahead * 0.1f);
        if (IsGround(place + (ahead * depth), out stand))
        {
            return true;
        }

        return IsGround(beside + (side * width), out stand) || IsGround(beside - (side * width), out stand) || IsGround(place - (ahead * StandRoom), out stand);
    }

    private bool IsGround(Vector3 point, out Vector3 ground)
    {
        if (!_game.Navigation.Paths.IsReady)
        {
            ground = point;
            return true;
        }

        return _game.Navigation.Paths.FindNearest(point, StandSlack, out ground);
    }

    private static float YawOf(Quaternion rotation)
    {
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, rotation);
        return MathF.Atan2(ahead.X, ahead.Z);
    }

    private static float Smooth(float share)
    {
        float at = Math.Clamp(share, 0, 1);
        return at * at * (3 - (2 * at));
    }
}
