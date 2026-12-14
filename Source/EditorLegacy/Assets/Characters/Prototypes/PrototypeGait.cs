using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;

/// <summary>
/// Makes a prototype body's takes from its proportions, so its feet stay planted whatever its size: an idle, a walk and a run for
/// every kind, and a take-off, a landing, flight and a hover for volants. Gaits are played in place: a planted foot slides back
/// under the body at exactly the take's speed, which comes from the leg's length (walks at a Froude number of 0.25, runs faster).
/// </summary>
public static class PrototypeGait
{
    public const float FrameRate = 30;

    private const float Gravity = 9.81f;

    /// <summary>How much of a leg's full length it reaches with, so a planted leg is never quite straight.</summary>
    private const float Reach = 0.985f;

    /// <summary>How much of its slide a planted foot makes ahead of its rest place; the rest it makes behind, rolling onto its toes.</summary>
    private const float Landing = 0.35f;

    /// <summary>The most a planted foot rolls onto its toes, in radians.</summary>
    private const float MaxRoll = 1.2f;

    /// <summary>The takes for the body's kind.</summary>
    public static IReadOnlyList<PrototypeTake> Make(PrototypeBody body)
    {
        PrototypeLeg[] legs = FindLegs(body);
        Gait walk;
        Gait run;
        if (legs.Length == 4)
        {
            walk = new Gait(Froude: 0.25f, Duty: 0.7f, Stride: 0.7f, Lift: 0.12f, Drop: 0.05f);
            run = new Gait(Froude: 0.9f, Duty: 0.45f, Stride: 0.9f, Lift: 0.2f, Drop: 0.08f);
        }
        else
        {
            walk = new Gait(Froude: 0.25f, Duty: 0.62f, Stride: 0.8f, Lift: 0.1f, Drop: 0.05f);
            run = new Gait(Froude: 1.2f, Duty: 0.38f, Stride: 1.1f, Lift: 0.25f, Drop: 0.08f);
        }

        List<PrototypeTake> takes =
        [
            MakeIdle(body, legs),
            MakeLocomotion(body, "Walk", legs, walk, Walk(legs)),
            MakeLocomotion(body, "Run", legs, run, Trot(legs)),
        ];

        if (body.Settings.Kind == PrototypeKind.Volant)
        {
            PrototypeTake takeOff = MakeTakeOff(body, legs);
            takes.Add(takeOff);
            PrototypeTake land = Reverse(takeOff, "Land");
            PrototypeTake fly = MakeFlight(body, legs, "Fly", amplitude: 0.9f, beat: 0.35f);
            PrototypeTake hover = MakeFlight(body, legs, "Float", amplitude: 0.45f, beat: 0.6f);
            takes.Add(land);
            takes.Add(fly);
            takes.Add(hover);
        }

        return takes;
    }

    /// <summary>How long the body's legs are: the hips' height over the ground at rest.</summary>
    public static float GetLegLength(PrototypeBody body)
    {
        int pelvis = body.Find("pelvis");
        return body.GetModelRest(pelvis).Y;
    }

    private static PrototypeLeg[] FindLegs(PrototypeBody body)
    {
        List<PrototypeLeg> legs = [];
        string contact = "toe";
        if (body.Settings.Kind == PrototypeKind.Humanoid)
        {
            contact = "ball";
        }

        AddLeg(body, legs, "thigh", "calf", "foot", contact, "_l", 0);
        AddLeg(body, legs, "thigh", "calf", "foot", contact, "_r", 0.5f);
        if (body.Settings.Kind != PrototypeKind.Humanoid)
        {
            AddLeg(body, legs, "upperarm", "lowerarm", "hand", "finger", "_l", 0.75f);
            AddLeg(body, legs, "upperarm", "lowerarm", "hand", "finger", "_r", 0.25f);
        }

        return [.. legs];
    }

    private static void AddLeg(PrototypeBody body, List<PrototypeLeg> legs, string top, string middle, string end, string contact, string side, float phase)
    {
        int topJoint = body.Find(top + side);
        if (topJoint < 0)
        {
            return;
        }

        int middleJoint = body.Find(middle + side);
        int endJoint = body.Find(end + side);
        int contactJoint = body.Find(contact + side);
        PrototypeLeg leg = new(topJoint, middleJoint, endJoint, contactJoint, phase);
        legs.Add(leg);
    }

    // A walk's order: hind left, front left, hind right, front right, a quarter apart, as a leg ahead by a phase plants that much
    // sooner, so the front left's 0.75 lands it a quarter after the hind left; two legs alternate.
    private static float[] Walk(PrototypeLeg[] legs)
    {
        float[] phases = new float[legs.Length];
        for (int index = 0; index < legs.Length; index++)
        {
            phases[index] = legs[index].Phase;
        }

        return phases;
    }

    // A trot: diagonal pairs land together; two legs alternate.
    private static float[] Trot(PrototypeLeg[] legs)
    {
        if (legs.Length == 4)
        {
            return [0, 0.5f, 0.5f, 0];
        }

        return [0, 0.5f];
    }

    private static PrototypeTake MakeIdle(PrototypeBody body, PrototypeLeg[] legs)
    {
        const float duration = 2.4f;
        int frames = (int)MathF.Round(duration * FrameRate);
        float leg = GetLegLength(body);
        List<JointTransform[]> poses = [];
        for (int frame = 0; frame <= frames; frame++)
        {
            float time = frame / (float)frames;
            float breath = MathF.Sin(time * MathF.Tau);
            PrototypePose pose = new(body);
            MoveHips(pose, new Vector3(0, -0.006f * leg * (1 + breath), 0), 0);
            BreatheSpine(pose, breath);
            foreach (PrototypeLeg each in legs)
            {
                Plant(pose, each, Vector3.Zero, 0);
            }

            PoseUpperBody(pose, time, swing: 0.04f, breath);
            poses.Add(pose.ToLocal());
        }

        return new PrototypeTake("Idle", true, FrameRate, poses, 0);
    }

    private static PrototypeTake MakeLocomotion(PrototypeBody body, string name, PrototypeLeg[] legs, Gait gait, float[] phases)
    {
        float leg = GetLegLength(body);
        float stance = gait.Stride * leg;
        float wantedSpeed = MathF.Sqrt(gait.Froude * Gravity * leg);
        float wantedCycle = stance / (wantedSpeed * gait.Duty);
        int frames = Math.Max(8, (int)MathF.Round(wantedCycle * FrameRate));
        float cycle = frames / FrameRate;
        float speed = stance / (gait.Duty * cycle);
        List<JointTransform[]> poses = [];
        for (int frame = 0; frame <= frames; frame++)
        {
            float time = frame / (float)frames;
            PrototypePose pose = new(body);
            Vector3[] steps = new Vector3[legs.Length];
            for (int index = 0; index < legs.Length; index++)
            {
                steps[index] = Step(gait, stance, leg, time + phases[index]);
            }

            SettleHips(pose, legs, steps, gait.Drop * leg);
            float breath = MathF.Sin(time * MathF.Tau * 2) * 0.3f;
            BreatheSpine(pose, breath);
            for (int index = 0; index < legs.Length; index++)
            {
                float lift = steps[index].Y / Math.Max(gait.Lift * leg, 1e-4f);
                Plant(pose, legs[index], steps[index], lift);
            }

            PoseUpperBody(pose, time, swing: 0.35f * gait.Stride, 0);
            poses.Add(pose.ToLocal());
        }

        return new PrototypeTake(name, true, FrameRate, poses, speed);
    }

    // Where a foot is from its rest place at a point of the cycle: on the ground sliding back at the gait's speed, then lifted forward.
    private static Vector3 Step(Gait gait, float stance, float leg, float phase)
    {
        float cycle = phase - MathF.Floor(phase);
        if (cycle < gait.Duty)
        {
            float planted = cycle / gait.Duty;
            return new Vector3(0, 0, (stance * Landing) - (stance * planted));
        }

        float swing = (cycle - gait.Duty) / (1 - gait.Duty);
        float forward = (1 - MathF.Cos(swing * MathF.PI)) / 2;
        float lift = gait.Lift * leg * MathF.Sin(swing * MathF.PI);
        return new Vector3(0, lift, (stance * (Landing - 1)) + (stance * forward));
    }

    // Lowers the hips, and tips the body for four legs, until every foot can reach where it steps.
    private static void SettleHips(PrototypePose pose, PrototypeLeg[] legs, Vector3[] steps, float most)
    {
        PrototypeBody body = pose.Body;
        float hind = 0;
        for (int index = 0; index < legs.Length; index++)
        {
            if (IsHind(body, legs[index]))
            {
                Vector3 top = body.GetModelRest(legs[index].Top);
                float drop = FindDrop(body, legs[index], top, steps[index]);
                hind = MathF.Min(hind, drop);
            }
        }

        hind = MathF.Max(hind, -most);
        MoveHips(pose, new Vector3(0, hind, 0), 0);

        // Then the chest tips down from the hips until the front legs reach, or up as far as they let it.
        float front = float.MaxValue;
        for (int index = 0; index < legs.Length; index++)
        {
            if (!IsHind(body, legs[index]))
            {
                Vector3 top = pose.GetModelPosition(legs[index].Top);
                float drop = FindDrop(body, legs[index], top, steps[index]);
                front = MathF.Min(front, drop);
            }
        }

        if (front < float.MaxValue)
        {
            int pelvis = body.Find("pelvis");
            int chest = body.Find("spine_03");
            float length = (body.GetModelRest(chest) - body.GetModelRest(pelvis)).Length();
            float rise = Math.Clamp(front, -length / 2, -hind);
            float pitch = -MathF.Asin(rise / length);
            MoveHips(pose, new Vector3(0, hind, 0), pitch);
        }
    }

    private static bool IsHind(PrototypeBody body, PrototypeLeg leg)
    {
        return body.Names[leg.Top].StartsWith("thigh", StringComparison.Ordinal);
    }

    // How far the leg's top must come down from where it is for the leg to reach its step; above zero when it could rise.
    private static float FindDrop(PrototypeBody body, PrototypeLeg leg, Vector3 top, Vector3 step)
    {
        Vector3 end = body.GetModelRest(leg.End) + step;
        float reach = (body.Rest[leg.Middle].Length() + body.Rest[leg.End].Length()) * Reach;
        float across = (end.X - top.X) * (end.X - top.X);
        float along = (end.Z - top.Z) * (end.Z - top.Z);
        float squared = MathF.Max((reach * reach) - across - along, 0);
        float upward = MathF.Sqrt(squared);
        return end.Y + upward - top.Y;
    }

    private static void MoveHips(PrototypePose pose, Vector3 offset, float pitch)
    {
        int pelvis = pose.Body.Find("pelvis");
        Vector3 rest = pose.Body.Rest[pelvis];
        pose.SetTranslation(pelvis, rest + offset);
        Quaternion tip = Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch);
        pose.SetLocal(pelvis, tip);
    }

    // Reaches the leg's foot to its step from rest: flat on the ground while planted, rolled onto its toes where the leg can't
    // reach the heel down, and toes up while lifted. The toes stay where they are planted either way.
    private static void Plant(PrototypePose pose, PrototypeLeg leg, Vector3 step, float lift)
    {
        PrototypeBody body = pose.Body;
        Vector3 contact = body.GetModelRest(leg.Contact) + step;
        Vector3 heel = body.GetModelRest(leg.End) - body.GetModelRest(leg.Contact);
        // A lifted hind foot points its toes up; a lifted front paw folds back at the wrist.
        float roll = -0.35f * lift;
        if (!IsHind(body, leg))
        {
            roll = 0.9f * lift;
        }

        if (lift <= 0)
        {
            roll = FindRoll(pose, leg, contact, heel);
        }

        Quaternion foot = Quaternion.CreateFromAxisAngle(Vector3.UnitX, roll);
        Vector3 rolled = Vector3.Transform(heel, foot);
        pose.Reach(leg.Top, leg.Middle, leg.End, contact + rolled);
        pose.SetModelRotation(leg.End, foot);
        if (lift <= 0)
        {
            pose.SetModelRotation(leg.Contact, Quaternion.Identity);
        }
    }

    // The least roll onto the toes that brings the heel within the leg's reach, none when it already is or no roll would.
    private static float FindRoll(PrototypePose pose, PrototypeLeg leg, Vector3 contact, Vector3 heel)
    {
        PrototypeBody body = pose.Body;
        float reach = (body.Rest[leg.Middle].Length() + body.Rest[leg.End].Length()) * Reach;
        Vector3 top = pose.GetModelPosition(leg.Top);
        if (Vector3.Distance(top, contact + heel) <= reach)
        {
            return 0;
        }

        Quaternion most = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MaxRoll);
        Vector3 mostRolled = Vector3.Transform(heel, most);
        if (Vector3.Distance(top, contact + mostRolled) > reach)
        {
            // Rolling does not bring this heel nearer, as for a front paw whose wrist rolls forward: the leg reaches as far as it can.
            return 0;
        }

        float low = 0;
        float high = MaxRoll;
        for (int step = 0; step < 24; step++)
        {
            float middle = (low + high) / 2;
            Quaternion foot = Quaternion.CreateFromAxisAngle(Vector3.UnitX, middle);
            Vector3 rolled = Vector3.Transform(heel, foot);
            if (Vector3.Distance(top, contact + rolled) <= reach)
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        return high;
    }

    private static void BreatheSpine(PrototypePose pose, float breath)
    {
        foreach (string spine in (string[])["spine_01", "spine_02", "spine_03"])
        {
            int joint = pose.Body.Find(spine);
            Quaternion lift = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.012f * breath);
            pose.SetLocal(joint, lift);
        }
    }

    // Swings a humanoid's arms against its legs, sways a tail and folds a volant's wings.
    private static void PoseUpperBody(PrototypePose pose, float time, float swing, float breath)
    {
        PrototypeBody body = pose.Body;
        float wave = MathF.Cos(time * MathF.Tau);
        if (body.Settings.Kind == PrototypeKind.Humanoid)
        {
            SwingArm(pose, "_l", swing * wave);
            SwingArm(pose, "_r", -swing * wave);
            int chest = body.Find("spine_04");
            Quaternion twist = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.12f * swing * wave);
            pose.SetLocal(chest, twist);
        }

        if (body.Settings.Kind == PrototypeKind.Volant)
        {
            FoldWings(pose, 1);
        }

        SwayTail(pose, time, 0.15f + (0.1f * MathF.Abs(breath)));
    }

    private static void SwingArm(PrototypePose pose, string side, float angle)
    {
        PrototypeBody body = pose.Body;
        int upper = body.Find("upperarm" + side);
        int lower = body.Find("lowerarm" + side);
        int hand = body.Find("hand" + side);
        Vector3 rest = body.Rest[lower];
        Quaternion back = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);
        Vector3 upperDirection = Vector3.Transform(rest, back);
        pose.Aim(upper, lower, upperDirection);
        Quaternion bend = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle - 0.3f);
        Vector3 lowerDirection = Vector3.Transform(body.Rest[hand], bend);
        pose.Aim(lower, hand, lowerDirection);
    }

    private static void SwayTail(PrototypePose pose, float time, float amplitude)
    {
        PrototypeBody body = pose.Body;
        for (int segment = 1; ; segment++)
        {
            int joint = body.Find($"tail_{segment:00}");
            if (joint < 0)
            {
                return;
            }

            float angle = amplitude * MathF.Sin((time * MathF.Tau) - (segment * 0.45f)) / segment * 1.5f;
            Quaternion sway = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
            pose.SetLocal(joint, sway);
        }
    }

    // Lays a volant's wings along its sides (1), or spreads them level (0), and between.
    private static void FoldWings(PrototypePose pose, float folded)
    {
        foreach ((string side, float mirror) in (ReadOnlySpan<(string, float)>)[("_l", 1), ("_r", -1)])
        {
            Vector3 spread = new(mirror, 0, 0);
            AimWing(pose, "wing_01", "wing_02", side, Vector3.Lerp(spread, new Vector3(0.35f * mirror, -0.15f, -1), folded));
            AimWing(pose, "wing_02", "wing_03", side, Vector3.Lerp(spread, new Vector3(0.15f * mirror, 0.05f, 1), folded));
            AimWing(pose, "wing_03", "wing_tip", side, Vector3.Lerp(spread, new Vector3(0.12f * mirror, -0.05f, -1), folded));
        }
    }

    // Beats a volant's wings: the inner bone leads and the outer ones follow, sweeping forward on the downstroke.
    private static void FlapWings(PrototypePose pose, float time, float amplitude)
    {
        foreach ((string side, float mirror) in (ReadOnlySpan<(string, float)>)[("_l", 1), ("_r", -1)])
        {
            AimWing(pose, "wing_01", "wing_02", side, Flap(mirror, amplitude, time, 0));
            AimWing(pose, "wing_02", "wing_03", side, Flap(mirror, amplitude * 1.2f, time, 0.06f));
            AimWing(pose, "wing_03", "wing_tip", side, Flap(mirror, amplitude * 1.4f, time, 0.12f));
        }
    }

    private static Vector3 Flap(float mirror, float amplitude, float time, float lag)
    {
        float beat = MathF.Sin((time - lag) * MathF.Tau);
        float angle = amplitude * beat * mirror;
        Quaternion up = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
        float back = MathF.Max(-beat, 0);
        Vector3 outward = new(mirror, 0, 0.25f * back);
        return Vector3.Transform(outward, up);
    }

    private static void AimWing(PrototypePose pose, string bone, string child, string side, Vector3 direction)
    {
        int joint = pose.Body.Find(bone + side);
        int next = pose.Body.Find(child + side);
        pose.Aim(joint, next, direction);
    }

    // Tucks the legs under and behind the body, as in flight (1), or leaves them hanging (0), and between.
    private static void TuckLegs(PrototypePose pose, PrototypeLeg[] legs, float tucked)
    {
        PrototypeBody body = pose.Body;
        foreach (PrototypeLeg leg in legs)
        {
            bool hind = body.Names[leg.Top].StartsWith("thigh", StringComparison.Ordinal);
            float sense = -1;
            if (!hind)
            {
                sense = 1;
            }

            Vector3 down = -Vector3.UnitY;
            Vector3 upper = Vector3.Lerp(down, new Vector3(0, -0.6f, sense), tucked);
            Vector3 lower = Vector3.Lerp(down, new Vector3(0, 0.3f, sense), tucked);
            pose.Aim(leg.Top, leg.Middle, upper);
            pose.Aim(leg.Middle, leg.End, lower);
        }
    }

    private static PrototypeTake MakeFlight(PrototypeBody body, PrototypeLeg[] legs, string name, float amplitude, float beat)
    {
        float span = body.Settings.WingSpan;
        float wide = MathF.Max(span, 0.1f);
        float cycle = beat * MathF.Sqrt(wide);
        float counted = MathF.Round(cycle * FrameRate);
        int frames = Math.Max(8, (int)counted);
        float leg = GetLegLength(body);
        List<JointTransform[]> poses = [];
        for (int frame = 0; frame <= frames; frame++)
        {
            float time = frame / (float)frames;
            PrototypePose pose = new(body);
            float bob = -0.04f * leg * MathF.Sin(time * MathF.Tau);
            MoveHips(pose, new Vector3(0, leg + bob, 0), 0);
            FlapWings(pose, time, amplitude);
            TuckLegs(pose, legs, amplitude);
            SwayTail(pose, time, 0.1f);
            poses.Add(pose.ToLocal());
        }

        return new PrototypeTake(name, true, FrameRate, poses, 0);
    }

    // Crouches, springs, spreads the wings and beats up to a leg's height above the ground with the legs tucked.
    private static PrototypeTake MakeTakeOff(PrototypeBody body, PrototypeLeg[] legs)
    {
        const float duration = 1.2f;
        int frames = (int)MathF.Round(duration * FrameRate);
        float leg = GetLegLength(body);
        List<JointTransform[]> poses = [];
        for (int frame = 0; frame <= frames; frame++)
        {
            float time = frame / (float)frames;
            PrototypePose pose = new(body);
            float crouch = Bump(time, 0, 0.25f, 0.4f);
            float rise = Ease((time - 0.25f) / 0.75f);
            float height = (-0.25f * leg * crouch) + (leg * rise);
            MoveHips(pose, new Vector3(0, height, 0), 0);
            float tucked = Ease((time - 0.4f) / 0.4f);
            if (tucked <= 0)
            {
                foreach (PrototypeLeg each in legs)
                {
                    Plant(pose, each, Vector3.Zero, 0);
                }
            }
            else
            {
                TuckLegs(pose, legs, tucked);
            }

            float spread = Ease((time - 0.15f) / 0.2f);
            FoldWings(pose, 1 - spread);
            if (spread >= 1)
            {
                float flaps = (time - 0.35f) / 0.65f * 2;
                FlapWings(pose, flaps, 0.9f);
            }

            SwayTail(pose, time, 0.1f);
            poses.Add(pose.ToLocal());
        }

        return new PrototypeTake("TakeOff", false, FrameRate, poses, 0);
    }

    // 0 outside the span, rising to 1 at its peak and back.
    private static float Bump(float time, float start, float peak, float end)
    {
        if (time <= start || time >= end)
        {
            return 0;
        }

        if (time < peak)
        {
            return Ease((time - start) / (peak - start));
        }

        return 1 - Ease((time - peak) / (end - peak));
    }

    private static float Ease(float amount)
    {
        float clamped = Math.Clamp(amount, 0, 1);
        return clamped * clamped * (3 - (2 * clamped));
    }

    private static PrototypeTake Reverse(PrototypeTake take, string name)
    {
        List<JointTransform[]> frames = [.. take.Frames];
        frames.Reverse();
        return new PrototypeTake(name, take.Loop, take.FrameRate, frames, take.Speed);
    }

    /// <param name="Froude">The speed for the leg's length: speed squared over gravity times leg length.</param>
    /// <param name="Duty">The share of the cycle a foot is planted.</param>
    /// <param name="Stride">How far a planted foot slides under the body, in leg lengths.</param>
    /// <param name="Lift">How high a foot lifts as it swings, in leg lengths.</param>
    /// <param name="Drop">The most the hips come down, in leg lengths; past it a foot rolls onto its toes to reach.</param>
    private readonly record struct Gait(float Froude, float Duty, float Stride, float Lift, float Drop);
}
