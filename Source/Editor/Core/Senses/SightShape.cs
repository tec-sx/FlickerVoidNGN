using System;
using System.Numerics;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Senses;

/// <summary>How far and how wide an entity's perceiver sees and hears, as its rows say, standing in the scene: angles whole and in degrees.</summary>
public readonly struct SightShape
{
    public const string PerceiverKind = "perceiver";
    public const string SensesKind = "senses";

    public readonly Vector3 Place;
    public readonly float Heading;
    public readonly float EyeHeight;
    public readonly float SightRange;
    public readonly float SightAngle;
    public readonly float NearRange;
    public readonly float HearingRange;

    /// <summary>The angle it sees best in; 0 for one with no senses of its own.</summary>
    public readonly float FocusAngle;

    public SightShape(EditorScene scene, SceneEntity entity, in Transform place)
    {
        Place = place.Position;
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, place.Rotation);
        Heading = MathF.Atan2(forward.X, forward.Z);
        EyeHeight = scene.ReadNumber(entity, PerceiverKind, "eyeHeight", 1.6f);
        SightRange = scene.ReadNumber(entity, PerceiverKind, "sightRange", 10);
        SightAngle = scene.ReadNumber(entity, PerceiverKind, "sightAngle", 120);
        NearRange = scene.ReadNumber(entity, PerceiverKind, "nearRange", 0);
        HearingRange = scene.ReadNumber(entity, PerceiverKind, "hearingRange", 15);
        FocusAngle = 0;
        if (scene.HasComponent(entity, SensesKind))
        {
            float focus = scene.ReadNumber(entity, SensesKind, "focusAngle", 60);
            FocusAngle = MathF.Min(focus, SightAngle);
        }
    }

    public Vector3 Eyes
    {
        get
        {
            return Place + new Vector3(0, EyeHeight, 0);
        }
    }

    /// <summary>The point on the ground this far away, turned from where it faces by the degrees, to its left for more than 0.</summary>
    public Vector3 At(float distance, float degrees)
    {
        float angle = Heading + float.DegreesToRadians(degrees);
        return Place + new Vector3(MathF.Sin(angle) * distance, 0, MathF.Cos(angle) * distance);
    }
}
