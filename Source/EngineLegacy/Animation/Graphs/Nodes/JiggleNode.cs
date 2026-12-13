using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>
/// Simulates the character's jiggle chains in the world at each chain's own rate: the tip of each bone swings on its pivot, pulled
/// back to where the animation puts it by the chain's stiffness and slowed by its damping, kept within its cone, half cone or
/// hinge, and out of the proxies it collides with; a spring chain's joints move instead of turning. The joints then turn toward
/// the simulated tips, as far as the weight says. A chain starts again where the animation puts it after a cut or a move farther
/// than <see cref="ResetDistance"/>.
/// </summary>
public sealed class JiggleNode : ProceduralNode
{
    private const int MostSteps = 4;

    /// <summary>How many times a tip swings out of each proxy, as swinging out of one may swing it into another.</summary>
    private const int CollisionPasses = 2;

    /// <summary>The jiggle chain the node simulates; empty simulates every chain of the character.</summary>
    public string Chain { get; set; } = "";

    /// <summary>How far the character may move in one frame, in metres, before its chains start again where the animation puts them.</summary>
    public float ResetDistance { get; set; } = 2;

    protected override void Modify(NodeContext context, CharacterRig rig, ModelPose model, float weight)
    {
        JiggleState state = context.State(static () => new JiggleState());
        foreach (RigJiggle chain in rig.Jiggle)
        {
            if (Chain.Length > 0 && chain.Name != Chain)
            {
                continue;
            }

            JiggleChainState simulation = state.Get(chain, model);
            Simulate(context, chain, simulation, model, weight);
        }
    }

    private void Simulate(NodeContext context, RigJiggle chain, JiggleChainState state, ModelPose model, float weight)
    {
        ProceduralInputs inputs = context.Inputs;
        CharacterJiggle settings = chain.Settings;
        bool springs = settings.Kind == JiggleKind.Spring;
        int count = chain.Joints.Length;
        Span<Vector3> animated = count <= 16 ? stackalloc Vector3[count] : new Vector3[count];
        Span<Vector3> pivots = count <= 16 ? stackalloc Vector3[count] : new Vector3[count];
        for (int index = 0; index < count; index++)
        {
            int joint = chain.Joints[index];
            Vector3 pivot = model.GetPosition(joint);
            Vector3 tip = springs ? pivot : FindTip(model, joint, state.Tips[index], settings.Length * inputs.UnitsPerMetre);
            pivots[index] = inputs.ToWorld(pivot);
            animated[index] = inputs.ToWorld(tip);
        }

        Vector3 place = inputs.Place.Translation;
        if (!state.Started || state.Cut != context.Cuts || Vector3.Distance(place, state.Place) > ResetDistance)
        {
            animated.CopyTo(state.Current);
            animated.CopyTo(state.Previous);
            state.Started = true;
            state.Cut = context.Cuts;
            state.Time = 0;
        }

        state.Place = place;
        Step(context, chain, state, model, animated, pivots);
        if (springs)
        {
            Move(chain, state, model, inputs, weight);
        }
        else
        {
            Turn(chain, state, model, inputs, weight, settings.Length * inputs.UnitsPerMetre);
        }
    }

    /// <summary>Steps the tips on by the frame's time at the chain's rate, no more than a few steps a frame.</summary>
    private static void Step(NodeContext context, RigJiggle chain, JiggleChainState state, ModelPose model, ReadOnlySpan<Vector3> animated, ReadOnlySpan<Vector3> pivots)
    {
        CharacterJiggle settings = chain.Settings;
        float rate = MathF.Max(settings.Rate, 1);
        float step = 1 / rate;
        state.Time += MathF.Abs(context.DeltaTime);
        int steps = (int)(state.Time * rate);
        state.Time -= steps * step;
        if (steps > MostSteps)
        {
            steps = MostSteps;
            state.Time = 0;
        }

        float keep = MathF.Max(0, 1 - (settings.Damping * step));
        float pull = MathF.Min(1, settings.Stiffness * step * step);
        for (int stepped = 0; stepped < steps; stepped++)
        {
            for (int index = 0; index < chain.Joints.Length; index++)
            {
                Vector3 current = state.Current[index];
                Vector3 velocity = (current - state.Previous[index]) * keep;
                state.Previous[index] = current;
                current += velocity + ((animated[index] - current) * pull);
                state.Current[index] = Constrain(context, chain, state, model, index, current, animated, pivots);
            }
        }
    }

    /// <summary>Keeps a tip on its bone's length from its pivot, within its limits and out of the proxies.</summary>
    private static Vector3 Constrain(NodeContext context, RigJiggle chain, JiggleChainState state, ModelPose model, int index, Vector3 tip, ReadOnlySpan<Vector3> animated, ReadOnlySpan<Vector3> pivots)
    {
        CharacterJiggle settings = chain.Settings;
        ProceduralInputs inputs = context.Inputs;
        if (settings.Kind == JiggleKind.Spring)
        {
            float radius = settings.Length > 0 ? settings.Length : 0.1f;
            Vector3 away = tip - animated[index];
            float distance = away.Length();
            if (distance > radius)
            {
                tip = animated[index] + (away * (radius / distance));
            }

            return Collide(chain, model, inputs, tip);
        }

        int from = state.HangsFrom[index];
        Vector3 pivot = from >= 0 ? state.Current[from] : pivots[index];
        Vector3 rest = animated[index] - pivots[index];
        float length = rest.Length();
        if (length < 1e-6f)
        {
            return tip;
        }

        Vector3 restDirection = rest / length;
        Vector3 direction = tip - pivot;
        if (settings.Kind == JiggleKind.Hinge)
        {
            Quaternion rotation = inputs.Place.Rotation * model.GetRotation(chain.Joints[index]);
            Vector3 axis = Vector3.Transform(Vector3.UnitX, rotation);
            direction -= axis * Vector3.Dot(direction, axis);
        }

        direction = Normalize(direction, restDirection);
        float limit = float.DegreesToRadians(settings.ConeAngle);
        direction = LimitCone(direction, restDirection, limit);
        if (settings.Kind == JiggleKind.HalfCone)
        {
            direction = KeepOutward(direction, restDirection, pivot, inputs);
        }

        tip = pivot + (direction * length);
        for (int pass = 0; pass < CollisionPasses; pass++)
        {
            foreach (RigProxy proxy in chain.Proxies)
            {
                Vector3 center = FindNearest(proxy, model, inputs, tip);
                direction = SwingOut(pivot, direction, length, center, proxy.Radius);
                tip = pivot + (direction * length);
            }
        }

        return tip;
    }

    /// <summary>
    /// Turns a bone's direction the least it takes for its tip to be out of a ball: the tips on the ball are a cone about the line
    /// from the ball's center through the pivot.
    /// </summary>
    private static Vector3 SwingOut(Vector3 pivot, Vector3 direction, float length, Vector3 center, float radius)
    {
        Vector3 tip = pivot + (direction * length);
        Vector3 off = pivot - center;
        float apart = off.Length();
        if (Vector3.Distance(tip, center) >= radius || apart < 1e-6f)
        {
            return direction;
        }

        Vector3 axis = off / apart;
        float cosine = ((radius * radius) - (length * length) - (apart * apart)) / (2 * length * apart);
        if (cosine <= -1)
        {
            return direction;
        }

        float limit = MathF.Acos(Math.Min(cosine, 1));
        return LimitCone(direction, axis, limit);
    }

    /// <summary>The point of the proxy's core nearest <paramref name="point"/>: its center, or along a capsule's axis.</summary>
    private static Vector3 FindNearest(RigProxy proxy, ModelPose model, ProceduralInputs inputs, Vector3 point)
    {
        JointTransform joint = model[proxy.Joint];
        Vector3 offset = joint.TransformPoint(proxy.Offset);
        Vector3 center = inputs.ToWorld(offset);
        if (proxy.Shape != ProxyShape.Capsule)
        {
            return center;
        }

        Quaternion rotation = inputs.Place.Rotation * joint.Rotation * proxy.Rotation;
        Vector3 axis = Vector3.Transform(Vector3.UnitY, rotation);
        float along = Math.Clamp(Vector3.Dot(point - center, axis), -proxy.Length / 2, proxy.Length / 2);
        return center + (axis * along);
    }

    /// <summary>Turns the direction back toward the rest direction until it is within the cone's half angle.</summary>
    private static Vector3 LimitCone(Vector3 direction, Vector3 rest, float limit)
    {
        float cosine = Math.Clamp(Vector3.Dot(direction, rest), -1, 1);
        float angle = MathF.Acos(cosine);
        if (angle <= limit || angle < 1e-6f)
        {
            return direction;
        }

        Vector3 axis = Vector3.Cross(rest, direction);
        if (axis.LengthSquared() < 1e-12f)
        {
            return rest;
        }

        Vector3 unit = Vector3.Normalize(axis);
        Quaternion turn = Quaternion.CreateFromAxisAngle(unit, limit);
        return Vector3.Transform(rest, turn);
    }

    /// <summary>Keeps a half cone's swing from turning in toward the character's middle, as a coat's tail never swings into the legs.</summary>
    private static Vector3 KeepOutward(Vector3 direction, Vector3 rest, Vector3 pivot, ProceduralInputs inputs)
    {
        Vector3 local = inputs.ToSkeleton(pivot);
        Vector3 outward = new(local.X, 0, local.Z);
        if (outward.LengthSquared() < 1e-10f)
        {
            return direction;
        }

        Vector3 unit = Vector3.Normalize(outward);
        Vector3 worldOutward = Vector3.Transform(unit, inputs.Place.Rotation);
        Vector3 swing = direction - rest;
        float inward = Vector3.Dot(swing, worldOutward);
        if (inward >= 0)
        {
            return direction;
        }

        Vector3 kept = direction - (worldOutward * inward);
        return Normalize(kept, rest);
    }

    /// <summary>Pushes a point out of every proxy the chain collides with.</summary>
    private static Vector3 Collide(RigJiggle chain, ModelPose model, ProceduralInputs inputs, Vector3 point)
    {
        foreach (RigProxy proxy in chain.Proxies)
        {
            Vector3 nearest = FindNearest(proxy, model, inputs, point);
            Vector3 away = point - nearest;
            if (away.Length() >= proxy.Radius)
            {
                continue;
            }

            Vector3 outward = Normalize(away, Vector3.UnitY);
            point = nearest + (outward * proxy.Radius);
        }

        return point;
    }

    /// <summary>Turns each joint, parents first, so its bone points at its simulated tip.</summary>
    private static void Turn(RigJiggle chain, JiggleChainState state, ModelPose model, ProceduralInputs inputs, float weight, float length)
    {
        for (int index = 0; index < chain.Joints.Length; index++)
        {
            int joint = chain.Joints[index];
            Vector3 pivot = model.GetPosition(joint);
            Vector3 tip = FindTip(model, joint, state.Tips[index], length);
            Vector3 wanted = inputs.ToSkeleton(state.Current[index]);
            Quaternion turn = LimbSolver.FromTo(tip - pivot, wanted - pivot);
            Quaternion share = Quaternion.Slerp(Quaternion.Identity, turn, weight);
            model.Rotate(joint, share);
        }
    }

    /// <summary>Moves each spring joint toward its simulated place.</summary>
    private static void Move(RigJiggle chain, JiggleChainState state, ModelPose model, ProceduralInputs inputs, float weight)
    {
        for (int index = 0; index < chain.Joints.Length; index++)
        {
            int joint = chain.Joints[index];
            Vector3 position = model.GetPosition(joint);
            Vector3 wanted = inputs.ToSkeleton(state.Current[index]);
            Vector3 moved = Vector3.Lerp(position, wanted, weight);
            model.SetPosition(joint, moved);
        }
    }

    /// <summary>The tip of the joint's bone: its child joint, else as far beyond the joint as its parent is behind it; <paramref name="length"/> above 0 sets the bone's length.</summary>
    private static Vector3 FindTip(ModelPose model, int joint, int child, float length)
    {
        Vector3 pivot = model.GetPosition(joint);
        Vector3 bone;
        if (child >= 0)
        {
            bone = model.GetPosition(child) - pivot;
        }
        else
        {
            int parent = model.Parents[joint];
            Vector3 behind = parent >= 0 ? model.GetPosition(parent) : pivot - Vector3.UnitY;
            bone = pivot - behind;
        }

        if (length > 0)
        {
            bone = Normalize(bone, -Vector3.UnitY) * length;
        }

        return pivot + bone;
    }

    private static Vector3 Normalize(Vector3 vector, Vector3 fallback)
    {
        float length = vector.Length();
        if (length < 1e-8f)
        {
            return fallback;
        }

        return vector / length;
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        base.Report(context, report);
        if (!Changed(context))
        {
            return;
        }

        List<string> chains = [];
        foreach (RigJiggle chain in context.Rig!.Jiggle)
        {
            if (Chain.Length == 0 || chain.Name == Chain)
            {
                chains.Add(chain.Name);
            }
        }

        report.Summary = string.Join(", ", chains);
        report.Add("Chains", chains.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
