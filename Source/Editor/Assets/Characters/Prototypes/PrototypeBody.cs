using System.Numerics;

using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Editor.Assets.Characters.Prototypes;

/// <summary>
/// A prototype character's body: the joints of its kind's skeleton it has, rested in the proportions its settings ask for, and the
/// flesh around each bone the generated mesh is made of. The skeleton's rotations are all identity, so a joint's model rotation is
/// its parents' turns alone.
/// </summary>
public sealed class PrototypeBody
{
    /// <summary>A humanoid's height at the engine's skeleton's proportions: its head joint and the top of its head above that.</summary>
    public const float HumanoidHeadTop = 0.2f;

    private const int MaxTailSegments = 12;

    private readonly Dictionary<string, int> _indices;

    private PrototypeBody(CharacterPrototype settings, List<string> names, List<int> parents, List<Vector3> rest, float[] radii)
    {
        Settings = settings;
        Names = names;
        Parents = parents;
        Rest = rest;
        Radii = radii;
        _indices = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int joint = 0; joint < names.Count; joint++)
        {
            _indices.Add(names[joint], joint);
        }
    }

    public CharacterPrototype Settings { get; }

    /// <summary>The joints' names, every joint after its parent.</summary>
    public IReadOnlyList<string> Names { get; }

    /// <summary>Each joint's parent's index, -1 for the first.</summary>
    public IReadOnlyList<int> Parents { get; }

    /// <summary>Each joint's place in its parent's space at rest, in metres.</summary>
    public IReadOnlyList<Vector3> Rest { get; }

    /// <summary>The flesh around the bone from each joint to its <see cref="FindMainChild"/>, in metres; zero for joints with none.</summary>
    public IReadOnlyList<float> Radii { get; }

    public int JointCount => Names.Count;

    /// <summary>The joint's index, -1 when the body has no joint of that name.</summary>
    public int Find(string name) => _indices.GetValueOrDefault(name, -1);

    public bool Has(string name) => _indices.ContainsKey(name);

    /// <summary>The joint's place in the model at rest.</summary>
    public Vector3 GetModelRest(int joint)
    {
        Vector3 place = Vector3.Zero;
        for (int current = joint; current >= 0; current = Parents[current])
        {
            place += Rest[current];
        }

        return place;
    }

    /// <summary>
    /// The child the joint's bone runs to: the hand's middle finger, else its first child that is not a twist, IK or other finger
    /// joint; -1 for a leaf.
    /// </summary>
    public int FindMainChild(int joint)
    {
        int preferred = Find(Names[joint].Replace("hand_", "middle_metacarpal_", StringComparison.Ordinal));
        if (preferred > joint && Parents[preferred] == joint)
        {
            return preferred;
        }

        for (int child = joint + 1; child < JointCount; child++)
        {
            if (Parents[child] == joint && !IsMeshless(Names[child]))
            {
                return child;
            }
        }

        return -1;
    }

    /// <summary>The body the settings ask for, from its kind's skeleton (the engine's humanoid, quadruped or volant).</summary>
    public static PrototypeBody Build(CharacterPrototype settings, SkeletonFile skeleton)
    {
        List<string> names = [];
        List<int> parents = [];
        List<Vector3> rest = [];
        Dictionary<string, int> indices = new(StringComparer.Ordinal);
        foreach (SkeletonFileJoint joint in skeleton.Joints)
        {
            if (!Keeps(settings, joint.Name))
            {
                continue;
            }

            int parent = -1;
            if (joint.Parent is { } parentName)
            {
                if (!indices.TryGetValue(parentName, out parent))
                {
                    continue;
                }
            }

            indices.Add(joint.Name, names.Count);
            names.Add(joint.Name);
            parents.Add(parent);
            rest.Add(joint.Translation);
        }

        Proportion(settings, names, parents, rest);
        float[] radii = new float[names.Count];
        PrototypeBody body = new(settings, names, parents, rest, radii);
        for (int joint = 0; joint < names.Count; joint++)
        {
            radii[joint] = PrototypeFlesh.GetRadius(body, joint);
        }

        return body;
    }

    /// <summary>Joints that carry no flesh of their own: twists, IK targets, the centre of mass and fingers past the hand's middle.</summary>
    public static bool IsMeshless(string name)
    {
        return name.Contains("twist", StringComparison.Ordinal)
            || name.StartsWith("ik_", StringComparison.Ordinal)
            || name == "center_of_mass"
            || name.StartsWith("index_", StringComparison.Ordinal)
            || name.StartsWith("ring_", StringComparison.Ordinal)
            || name.StartsWith("pinky_", StringComparison.Ordinal)
            || name.StartsWith("thumb_", StringComparison.Ordinal)
            || name.StartsWith("middle_0", StringComparison.Ordinal);
    }

    private static bool Keeps(CharacterPrototype settings, string name)
    {
        if (name.StartsWith("tail_", StringComparison.Ordinal))
        {
            int segment = int.Parse(name.AsSpan(5), System.Globalization.CultureInfo.InvariantCulture);
            int segments = Math.Clamp(settings.TailSegments, 1, MaxTailSegments);
            return settings.Tail && segment <= segments;
        }

        bool frontLeg = name.StartsWith("upperarm", StringComparison.Ordinal)
            || name.StartsWith("lowerarm", StringComparison.Ordinal)
            || name.StartsWith("hand_", StringComparison.Ordinal)
            || name.StartsWith("finger_", StringComparison.Ordinal);
        if (settings.Kind == PrototypeKind.Volant && frontLeg)
        {
            return settings.Legs >= 4;
        }

        return true;
    }

    private static void Proportion(CharacterPrototype settings, List<string> names, List<int> parents, List<Vector3> rest)
    {
        switch (settings.Kind)
        {
            case PrototypeKind.Humanoid:
                ProportionHumanoid(settings, names, parents, rest);
                break;
            case PrototypeKind.Quadruped:
                ProportionQuadruped(settings, names, parents, rest);
                break;
            case PrototypeKind.Volant:
                ProportionVolant(settings, names, parents, rest);
                break;
        }
    }

    private static void ProportionHumanoid(CharacterPrototype settings, List<string> names, List<int> parents, List<Vector3> rest)
    {
        float headY = ModelY(names.IndexOf("head"), parents, rest);
        float scale = settings.Height / (headY + HumanoidHeadTop);
        for (int joint = 0; joint < names.Count; joint++)
        {
            Vector3 place = rest[joint] * scale;
            if (settings.Gender == PrototypeGender.Female)
            {
                place = Widen(names[joint], place);
            }

            rest[joint] = place;
        }
    }

    // A female build: narrower shoulders, broader hips, set by how far the clavicles and thighs sit from the middle.
    private static Vector3 Widen(string name, Vector3 place)
    {
        if (name.StartsWith("clavicle_", StringComparison.Ordinal) || name.StartsWith("upperarm_", StringComparison.Ordinal) && !name.Contains("twist", StringComparison.Ordinal))
        {
            return place with { X = place.X * 0.85f };
        }

        if (name.StartsWith("thigh_", StringComparison.Ordinal) && !name.Contains("twist", StringComparison.Ordinal))
        {
            return place with { X = place.X * 1.15f };
        }

        return place;
    }

    private static void ProportionQuadruped(CharacterPrototype settings, List<string> names, List<int> parents, List<Vector3> rest)
    {
        float length = SpineLength(names, rest);
        float scale = settings.Size / length;
        Scale(rest, scale);
        float chest = ModelY(names.IndexOf("spine_03"), parents, rest);
        RaiseHips(names, parents, rest, settings.Height - chest);
        FitFrontLegs(names, parents, rest);
    }

    private static void ProportionVolant(CharacterPrototype settings, List<string> names, List<int> parents, List<Vector3> rest)
    {
        float length = SpineLength(names, rest);
        float scale = settings.Size / length;
        Scale(rest, scale);
        float halfSpan = ModelX(names.IndexOf("wing_tip_l"), parents, rest);
        float shoulder = ModelX(names.IndexOf("wing_01_l"), parents, rest);
        float wingScale = ((settings.WingSpan / 2) - shoulder) / (halfSpan - shoulder);
        ScaleLeg(names, rest, wingScale, "wing_02_", "wing_03_", "wing_tip_");
        FitFrontLegs(names, parents, rest);
    }

    // Lengthens or shortens the hind legs so the hips, and the chest with them, stand higher by the rise.
    private static void RaiseHips(List<string> names, List<int> parents, List<Vector3> rest, float rise)
    {
        float reach = LegReach(names, parents, rest, "thigh_l");
        float factor = (reach + rise) / reach;
        ScaleLeg(names, rest, factor, "thigh_", "calf_", "foot_", "toe_");
        int pelvis = names.IndexOf("pelvis");
        rest[pelvis] = rest[pelvis] with { Y = rest[pelvis].Y + rise };
    }

    // Lengthens or shortens the front legs below the shoulders so their paws stand on the ground, when there are front legs.
    private static void FitFrontLegs(List<string> names, List<int> parents, List<Vector3> rest)
    {
        int upperarm = names.IndexOf("upperarm_l");
        if (upperarm < 0)
        {
            return;
        }

        float shoulderY = ModelY(upperarm, parents, rest);
        float below = LegReach(names, parents, rest, "upperarm_l") + rest[upperarm].Y;
        float factor = shoulderY / below;
        ScaleLeg(names, rest, factor, "lowerarm_", "hand_", "finger_");
    }

    private static float LegReach(List<string> names, List<int> parents, List<Vector3> rest, string top)
    {
        int joint = names.IndexOf(top);
        if (joint < 0)
        {
            return 0;
        }

        float reach = 0;
        for (int child = joint; child >= 0;)
        {
            reach -= rest[child].Y;
            int next = -1;
            for (int candidate = child + 1; candidate < names.Count; candidate++)
            {
                if (parents[candidate] == child)
                {
                    next = candidate;
                    break;
                }
            }

            child = next;
        }

        return reach;
    }

    private static void ScaleLeg(List<string> names, List<Vector3> rest, float factor, params string[] prefixes)
    {
        for (int joint = 0; joint < names.Count; joint++)
        {
            foreach (string prefix in prefixes)
            {
                if (names[joint].StartsWith(prefix, StringComparison.Ordinal))
                {
                    rest[joint] *= factor;
                }
            }
        }
    }

    private static float SpineLength(List<string> names, List<Vector3> rest)
    {
        float length = 0;
        foreach (string spine in (string[])["spine_01", "spine_02", "spine_03"])
        {
            length += rest[names.IndexOf(spine)].Length();
        }

        return length;
    }

    private static void Scale(List<Vector3> rest, float scale)
    {
        for (int joint = 0; joint < rest.Count; joint++)
        {
            rest[joint] *= scale;
        }
    }

    private static float ModelY(int joint, List<int> parents, List<Vector3> rest)
    {
        float y = 0;
        for (int current = joint; current >= 0; current = parents[current])
        {
            y += rest[current].Y;
        }

        return y;
    }

    private static float ModelX(int joint, List<int> parents, List<Vector3> rest)
    {
        float x = 0;
        for (int current = joint; current >= 0; current = parents[current])
        {
            x += rest[current].X;
        }

        return x;
    }
}
