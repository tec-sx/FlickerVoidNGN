using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Extensions.Gameplay.Character.Styles;

/// <summary>
/// Lays the character's locomotion style over its clips, ported from the Unreal project's rig units: the hip swing (the pelvis's
/// turn, sway and bob away from rest scaled, the spine turning back against it, a lean), the arm swing (the wrists swung forward
/// and back with the walk's cycle, contralaterally, through springs as stiff as the arms) and the step width (the feet pushed out
/// or in, less while planted, through springs, never closer than the style allows), the feet and hands brought there by their
/// limbs. The style is the first of <see cref="Styles"/> whose tag the character holds, else the character file's, blended to
/// over <see cref="BlendTime"/>.
/// </summary>
public sealed class LocomotionStyleNode : ProceduralNode
{
    private const float FullLean = 15;
    private const float ForwardSwing = 0.20f;
    private const float OutwardSwing = 0.04f;
    private const float UpwardSwing = 0.06f;
    private const float WristPitch = 15;
    private const float WristRoll = 8;
    private const float MostStep = 0.15f;
    private const float PlantedHeight = 0.05f;
    private const float MostWristSpeed = 5;
    private const float MostFootSpeed = 3;

    private static readonly float[] SpineShares = new float[] { 0.5f, 0.33f, 0.17f };

    /// <summary>The style of a character whose file names none: it walks as animated.</summary>
    private static readonly LocomotionStyle AsAnimated = new LocomotionStyle();

    private readonly CharacterTrait _trait;

    /// <summary>A node reading what <paramref name="trait"/> found and keeps.</summary>
    public LocomotionStyleNode(CharacterTrait trait)
    {
        _trait = trait;
    }

    public string Pelvis = "pelvis";

    /// <summary>The spine's joints from the pelvis up, the first three of which turn back against the pelvis and all lean.</summary>
    public List<string> Spine = new List<string>(new string[] { "spine_01", "spine_02", "spine_03" });

    public string LeftArm = "Arm.Left";

    public string RightArm = "Arm.Right";

    /// <summary>The scope whose cycle the arms swing with.</summary>
    public string Scope = "FullBody";

    /// <summary>The share of the cycle at which the right arm is furthest forward, a quarter on in the cycle's own terms.</summary>
    public float PhaseOffset;

    public List<TaggedStyle> Styles = new List<TaggedStyle>();

    /// <summary>The seconds a new style takes to come most of the way in; 0 changes at once.</summary>
    public float BlendTime = 0.5f;

    protected override object? CompileModify(GraphCompileContext context)
    {
        int pelvis = context.Skeleton.Find(Pelvis);
        if (pelvis < 0)
        {
            throw context.Error("sways the joint " + Pelvis + ", which the skeleton hasn't.");
        }

        int[] spine = new int[Spine.Count];
        for (int index = 0; index < Spine.Count; index++)
        {
            spine[index] = context.Skeleton.Find(Spine[index]);
            if (spine[index] < 0)
            {
                throw context.Error("turns the joint " + Spine[index] + ", which the skeleton hasn't.");
            }
        }

        int scope = context.FindScope(Scope);
        return new Joints(pelvis, spine, scope);
    }

    protected override void Modify(NodeContext context, ActorRig rig, ModelPose model, float weight)
    {
        StyleState state = context.State<StyleState>();
        float seconds = Math.Max(context.DeltaTime, 0);
        CharacterRigging? rigging = _trait.FindRigging(rig);
        Follow(context, rigging, state, seconds);
        LocomotionStyle style = state.Style;
        Joints joints = ModifyData<Joints>(context);
        ReadOnlySpan<JointTransform> rest = context.Body.Skeleton.ModelRestPose;
        float units = context.Inputs.UnitsPerMetre;
        float energy = Math.Clamp(style.Energy, 0.3f, 2);
        RigFeet? feet = null;
        if (rigging is not null)
        {
            feet = rigging.Feet;
        }

        Span<Vector3> footPlaces = stackalloc Vector3[2];
        Span<Quaternion> footTurns = stackalloc Quaternion[2];
        if (feet is not null)
        {
            footPlaces[0] = model.GetPosition(feet.Left.End);
            footPlaces[1] = model.GetPosition(feet.Right.End);
            footTurns[0] = model.GetRotation(feet.Left.End);
            footTurns[1] = model.GetRotation(feet.Right.End);
        }

        bool swayed = SwingHips(model, joints, rest, style, energy, weight);
        Lean(model, joints, style, weight);
        if (feet is not null)
        {
            Step(model, feet, rest, state, style, units, seconds, weight, swayed, footPlaces, footTurns);
        }

        float cycle = context.ScopePhase(joints.Scope) + PhaseOffset;
        float swing = MathF.Sin((cycle - MathF.Floor(cycle)) * MathF.Tau);
        float asymmetry = Math.Clamp(style.ArmAsymmetry, -1, 1);
        float leftShare = 1 - Math.Max(0, asymmetry);
        float rightShare = 1 + Math.Min(0, asymmetry);
        RigLimb? left;
        if (rig.Limbs.TryGetValue(LeftArm, out left))
        {
            SwingArm(model, left, rest, state, 0, -swing, leftShare, style, energy, units, seconds, weight);
        }

        RigLimb? right;
        if (rig.Limbs.TryGetValue(RightArm, out right))
        {
            SwingArm(model, right, rest, state, 1, swing, rightShare, style, energy, units, seconds, weight);
        }
    }

    /// <summary>Moves the style toward the first tagged one the character holds, else the character's own, else a walk as animated.</summary>
    private void Follow(NodeContext context, CharacterRigging? rigging, StyleState state, float seconds)
    {
        LocomotionStyle target = AsAnimated;
        if (rigging is not null)
        {
            target = rigging.Style;
        }

        foreach (TaggedStyle tagged in Styles)
        {
            if (context.HasTag(tagged.Tag))
            {
                target = tagged.Style.Resolve();
                break;
            }
        }

        state.Time += seconds;
        if (!state.Started || BlendTime <= 0)
        {
            state.Style.CopyFrom(target);
            state.Started = true;
            return;
        }

        float share = 1 - MathF.Exp(-seconds / BlendTime);
        state.Style.Blend(state.Style, target, share);
    }

    /// <summary>Scales the pelvis's turn, sway and bob away from rest, turning the spine back against the change; whether it moved.</summary>
    private static bool SwingHips(ModelPose model, Joints joints, ReadOnlySpan<JointTransform> rest, LocomotionStyle style, float energy, float weight)
    {
        int pelvis = joints.Pelvis;
        JointTransform resting = rest[pelvis];
        Quaternion turned = model.GetRotation(pelvis);
        Vector3 placed = model.GetPosition(pelvis);
        float swing = style.HipSwing * float.Lerp(0.8f, 1.2f, energy - 0.5f);
        float lateral = style.HipLateral * energy;
        float bob = style.HipBob * energy;
        if (MathF.Abs(swing - 1) < 1e-6f && MathF.Abs(lateral - 1) < 1e-6f && MathF.Abs(bob - 1) < 1e-6f)
        {
            return false;
        }

        Quaternion fromRest = Quaternion.Conjugate(resting.Rotation) * turned;
        Quaternion scaled = Scale(fromRest, swing);
        Vector3 moved = placed - resting.Translation;
        moved.X *= lateral;
        moved.Y *= bob;
        Quaternion wanted = Quaternion.Normalize(resting.Rotation * scaled);
        Quaternion rotation = Quaternion.Slerp(turned, wanted, weight);
        Vector3 position = Vector3.Lerp(placed, resting.Translation + moved, weight);
        Quaternion change = rotation * Quaternion.Conjugate(turned);
        model.SetRotation(pelvis, rotation);
        model.SetPosition(pelvis, position);
        CounterTurn(model, joints.Spine, change, style.SpineCompensation * weight);
        return true;
    }

    /// <summary>Turns the lower spine back against the pelvis's change, the lowest joint most, as the Unreal hip swing does.</summary>
    private static void CounterTurn(ModelPose model, int[] spine, Quaternion change, float compensation)
    {
        int count = Math.Min(spine.Length, SpineShares.Length);
        if (count == 0 || compensation <= 0)
        {
            return;
        }

        float total = 0;
        for (int index = 0; index < count; index++)
        {
            total += SpineShares[index];
        }

        Quaternion back = Scale(Quaternion.Conjugate(change), Math.Clamp(compensation, 0, 1));
        for (int index = 0; index < count; index++)
        {
            Quaternion share = Scale(back, SpineShares[index] / total);
            model.Rotate(spine[index], share);
        }
    }

    private static void Lean(ModelPose model, Joints joints, LocomotionStyle style, float weight)
    {
        float lean = Math.Clamp(style.SpineLean, -1, 1) * weight;
        if (lean == 0 || joints.Spine.Length == 0)
        {
            return;
        }

        float angle = float.DegreesToRadians(FullLean) * lean / joints.Spine.Length;
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);
        foreach (int joint in joints.Spine)
        {
            model.Rotate(joint, turn);
        }
    }

    /// <summary>
    /// Pushes the feet out or in by the step width, a planted foot less, through springs, keeps them apart and brings the legs to
    /// them, turned as the clips turned them; with no change and no sway the legs are left alone.
    /// </summary>
    private static void Step(
        ModelPose model, RigFeet feet, ReadOnlySpan<JointTransform> rest, StyleState state, LocomotionStyle style, float units, float seconds,
        float weight, bool swayed, Span<Vector3> places, Span<Quaternion> turns)
    {
        float stiffness = Math.Clamp(style.LegStiffness, 0, 1);
        float spring = float.Lerp(10, 60, stiffness * stiffness);
        float damping = float.Lerp(0.4f, 1.1f, stiffness);
        float noise = Noise(state.Time, 100, 0.7f);
        float width = style.StepWidth * (1 + (noise * style.Randomness * 0.5f));
        bool moved = swayed;
        for (int foot = 0; foot < 2; foot++)
        {
            RigLimb leg = foot == 0 ? feet.Left : feet.Right;
            float outward = foot == 0 ? 1 : -1;
            float lift = places[foot].Y - rest[leg.End].Translation.Y;
            float planted = 1 - Math.Clamp(lift / (PlantedHeight * units), 0, 1);
            float wanted = width * MostStep * units * outward * float.Lerp(1, 0.3f, planted);
            if (seconds > 0)
            {
                float offset = state.Feet[foot];
                float speed = state.FootSpeeds[foot];
                Settle(ref offset, ref speed, wanted, spring, damping, seconds, MostFootSpeed * units);
                state.Feet[foot] = offset;
                state.FootSpeeds[foot] = speed;
            }

            float applied = state.Feet[foot] * weight;
            places[foot].X += applied;
            moved |= MathF.Abs(applied) > 1e-7f;
        }

        float apart = places[0].X - places[1].X;
        float least = style.MinStepSeparation * units;
        if (least > 0 && apart < least)
        {
            float push = (least - apart) * 0.5f;
            places[0].X += push;
            places[1].X -= push;
            moved = true;
        }

        if (!moved)
        {
            return;
        }

        LimbReach.Reach(model, feet.Left, places[0], turns[0], true, 1, rest);
        LimbReach.Reach(model, feet.Right, places[1], turns[1], true, 1, rest);
    }

    /// <summary>Swings the arm's wrist with the cycle (1 furthest forward), through its spring, and brings the arm to it.</summary>
    private static void SwingArm(
        ModelPose model, RigLimb arm, ReadOnlySpan<JointTransform> rest, StyleState state, int side, float swing, float share,
        LocomotionStyle style, float energy, float units, float seconds, float weight)
    {
        float stiffness = Math.Clamp(style.ArmStiffness, 0, 1);
        float noise = Noise(state.Time, side * 5000, 0.8f);
        float amount = style.ArmSwing * energy * share * (1 + (noise * style.Randomness));
        float reach = amount * float.Lerp(1.15f, 0.9f, stiffness);
        float outward = side == 0 ? 1 : -1;
        float extreme = MathF.Abs(swing);
        Vector3 wanted = new Vector3(OutwardSwing * extreme * outward, UpwardSwing * extreme, ForwardSwing * swing);
        wanted *= reach * units;
        if (seconds > 0)
        {
            float spring = float.Lerp(8, 80, stiffness * stiffness);
            float damping = float.Lerp(0.3f, 1.2f, stiffness);
            Vector3 offset = state.Wrists[side];
            Vector3 speed = state.WristSpeeds[side];
            Settle(ref offset, ref speed, wanted, spring, damping, seconds, MostWristSpeed * units);
            state.Wrists[side] = offset;
            state.WristSpeeds[side] = speed;
        }

        Vector3 applied = state.Wrists[side] * weight;
        if (applied.LengthSquared() < 1e-14f && amount == 0)
        {
            return;
        }

        float roll = WristRoll * swing * amount * float.Lerp(1.5f, 0.3f, stiffness) * -outward;
        float pitch = -WristPitch * swing * amount;
        Quaternion pitching = Quaternion.CreateFromAxisAngle(Vector3.UnitX, float.DegreesToRadians(pitch) * weight);
        Quaternion rolling = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, float.DegreesToRadians(roll) * weight);
        Quaternion wrist = model.GetRotation(arm.End);
        Quaternion turned = Quaternion.Normalize(pitching * rolling * wrist);
        Vector3 position = model.GetPosition(arm.End) + applied;
        LimbReach.Reach(model, arm, position, turned, true, 1, rest);
    }

    /// <summary>A spring-damper step toward the target, semi-implicit, its speed held under <paramref name="most"/>.</summary>
    private static void Settle(ref float offset, ref float speed, float target, float spring, float damping, float seconds, float most)
    {
        float push = (-spring * (offset - target)) - (damping * speed * spring);
        speed = Math.Clamp(speed + (push * seconds), -most, most);
        offset += speed * seconds;
    }

    private static void Settle(ref Vector3 offset, ref Vector3 speed, Vector3 target, float spring, float damping, float seconds, float most)
    {
        Vector3 push = (-spring * (offset - target)) - (damping * spring * speed);
        speed += push * seconds;
        float fast = speed.Length();
        if (fast > most)
        {
            speed *= most / fast;
        }

        offset += speed * seconds;
    }

    /// <summary>The Unreal rig units' smooth noise of three sines, -1 to 1.</summary>
    private static float Noise(float time, int seed, float frequency)
    {
        float shift = seed * 0.7123f;
        float noise = MathF.Sin(((time * frequency) + shift) * 2.13f) * 0.5f;
        noise += MathF.Sin(((time * frequency * 1.7f) + shift) * 3.51f) * 0.3f;
        noise += MathF.Sin(((time * frequency * 2.3f) + shift) * 5.17f) * 0.2f;
        return Math.Clamp(noise, -1, 1);
    }

    /// <summary>The rotation turned <paramref name="amount"/> times as far about its own axis, past it for more than 1.</summary>
    private static Quaternion Scale(Quaternion rotation, float amount)
    {
        Quaternion shortest = rotation.W < 0 ? Quaternion.Negate(rotation) : rotation;
        float w = Math.Clamp(shortest.W, -1, 1);
        float angle = 2 * MathF.Acos(w);
        Vector3 axis = new Vector3(shortest.X, shortest.Y, shortest.Z);
        float length = axis.Length();
        if (length < 1e-7f)
        {
            return Quaternion.Identity;
        }

        Vector3 unit = axis / length;
        return Quaternion.CreateFromAxisAngle(unit, angle * amount);
    }

    private sealed class Joints
    {
        public readonly int Pelvis;

        public readonly int[] Spine;

        public readonly int Scope;

        public Joints(int pelvis, int[] spine, int scope)
        {
            Pelvis = pelvis;
            Spine = spine;
            Scope = scope;
        }
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        base.ReadFields(data, reader);
        Pelvis = reader.ReadString(data, "pelvis", Pelvis);
        Spine = reader.ReadStringList(data, "spine", Spine);
        LeftArm = reader.ReadString(data, "leftArm", LeftArm);
        RightArm = reader.ReadString(data, "rightArm", RightArm);
        Scope = reader.ReadString(data, "scope", Scope);
        PhaseOffset = reader.ReadFloat(data, "phaseOffset", PhaseOffset);
        Styles = reader.ReadObjects(data, "styles", Styles);
        BlendTime = reader.ReadFloat(data, "blendTime", BlendTime, 0, 60);
    }
}
