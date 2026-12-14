using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;

/// <summary>How thick a prototype body's flesh is around each bone: a share of the body's size by the bone's kind, stouter with weight.</summary>
internal static class PrototypeFlesh
{
    /// <summary>The body-mass index a humanoid of the default weight for its height has, around which weight thickens or thins it.</summary>
    private const float UsualMassIndex = 23;

    /// <summary>The flesh around the joint's bone, in metres; zero for a joint with none.</summary>
    public static float GetRadius(PrototypeBody body, int joint)
    {
        string name = body.Names[joint];
        if (PrototypeBody.IsMeshless(name) || joint == 0)
        {
            return 0;
        }

        CharacterPrototype settings = body.Settings;
        float share = GetShare(settings.Kind, name);
        if (share <= 0)
        {
            return 0;
        }

        if (settings.Kind == PrototypeKind.Humanoid)
        {
            float massIndex = settings.Weight / (settings.Height * settings.Height);
            float stoutness = MathF.Sqrt(massIndex / UsualMassIndex);
            return share * settings.Height * stoutness;
        }

        float radius = share * settings.Size * KindSpine(settings.Kind);
        if (name.StartsWith("tail_", StringComparison.Ordinal))
        {
            int segment = int.Parse(name.AsSpan(5), System.Globalization.CultureInfo.InvariantCulture);
            float taper = 1 - ((segment - 1) / (float)Math.Max(settings.TailSegments, 1) * 0.7f);
            radius *= taper;
        }

        return radius;
    }

    // The spine's length from hips to chest of the kind's skeleton at a size of one, which the shares below are of.
    private static float KindSpine(PrototypeKind kind)
    {
        if (kind == PrototypeKind.Quadruped)
        {
            return 0.58f;
        }

        return 0.32f;
    }

    // Shares of a humanoid's height, or of a quadruped's or volant's spine length.
    private static float GetShare(PrototypeKind kind, string name)
    {
        string bone = name;
        if (name.EndsWith("_l", StringComparison.Ordinal) || name.EndsWith("_r", StringComparison.Ordinal))
        {
            bone = name[..^2];
        }

        if (bone.StartsWith("tail_", StringComparison.Ordinal))
        {
            bone = "tail";
        }

        if (bone.StartsWith("spine_", StringComparison.Ordinal))
        {
            bone = "spine";
        }

        if (bone.StartsWith("neck_", StringComparison.Ordinal))
        {
            bone = "neck";
        }

        return kind switch
        {
            PrototypeKind.Humanoid => bone switch
            {
                "pelvis" => 0.075f,
                "spine" => 0.072f,
                "neck" => 0.03f,
                "head" => 0.055f,
                "clavicle" => 0.025f,
                "upperarm" => 0.028f,
                "lowerarm" => 0.023f,
                "hand" => 0.022f,
                "middle_metacarpal" => 0.02f,
                "thigh" => 0.042f,
                "calf" => 0.031f,
                "foot" => 0.025f,
                "ball" => 0.02f,
                _ => 0,
            },
            PrototypeKind.Quadruped => bone switch
            {
                "pelvis" => 0.17f,
                "spine" => 0.19f,
                "neck" => 0.1f,
                "head" => 0.13f,
                "thigh" => 0.11f,
                "calf" => 0.065f,
                "foot" => 0.05f,
                "toe" => 0.05f,
                "upperarm" => 0.09f,
                "lowerarm" => 0.06f,
                "hand" => 0.05f,
                "finger" => 0.05f,
                "tail" => 0.06f,
                _ => 0,
            },
            _ => bone switch
            {
                "pelvis" => 0.24f,
                "spine" => 0.27f,
                "neck" => 0.12f,
                "head" => 0.18f,
                "wing_01" => 0.12f,
                "wing_02" => 0.09f,
                "wing_03" => 0.06f,
                "wing_tip" => 0.04f,
                "thigh" => 0.11f,
                "calf" => 0.07f,
                "foot" => 0.05f,
                "toe" => 0.05f,
                "upperarm" => 0.1f,
                "lowerarm" => 0.07f,
                "hand" => 0.05f,
                "finger" => 0.05f,
                "tail" => 0.08f,
                _ => 0,
            },
        };
    }
}
