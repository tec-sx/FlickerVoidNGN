using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation;

namespace Straylight.Extensions.Gameplay.Character;

/// <summary>
/// How a character walks, ported from FVLocomotionStyleData and laid over its clips by the locomotion style node: how much of its
/// pelvis's turn, sway and bob it keeps, how its spine counters the pelvis and leans, how far and how stiffly its arms swing, how
/// wide it steps, how much it varies, all scaled by its energy. The defaults change nothing (Unreal's swung the arms, but here
/// the style lies over clips that swing them already); <see cref="Presets"/> are the Unreal project's.
/// </summary>
public sealed class LocomotionStyle : IAnimationData
{
    /// <summary>The styles of the Unreal project's notes, by name.</summary>
    public static IReadOnlyDictionary<string, LocomotionStyle> Presets { get; } = new Dictionary<string, LocomotionStyle>(StringComparer.Ordinal)
    {
        ["Masculine"] = new LocomotionStyle { HipSwing = 0.8f, ArmSwing = 0.8f, StepWidth = 0.2f, ArmStiffness = 0.6f, LegStiffness = 0.6f, Randomness = 0.08f },
        ["Feminine"] = new LocomotionStyle { HipSwing = 1.5f, ArmSwing = 1, StepWidth = -0.3f, ArmStiffness = 0.35f, LegStiffness = 0.35f, Randomness = 0.12f },
        ["Tired"] = new LocomotionStyle { HipSwing = 0.5f, ArmSwing = 0.4f, ArmStiffness = 0.25f, LegStiffness = 0.25f, Randomness = 0.15f, SpineLean = 0.3f, Energy = 0.6f },
        ["Drunk"] = new LocomotionStyle { HipSwing = 1.6f, HipLateral = 1.6f, ArmSwing = 0.3f, StepWidth = 0.3f, ArmStiffness = 0.15f, LegStiffness = 0.15f, Randomness = 0.35f },
        ["Alert"] = new LocomotionStyle { HipSwing = 0.6f, ArmSwing = 0.5f, StepWidth = 0.1f, ArmStiffness = 0.85f, LegStiffness = 0.85f, Randomness = 0.05f, SpineLean = 0.1f },
        ["Military"] = new LocomotionStyle { HipSwing = 0.7f, ArmSwing = 0.9f, StepWidth = 0.3f, ArmStiffness = 0.95f, LegStiffness = 0.95f, Randomness = 0.02f },
    };

    /// <summary>How much of the pelvis's turn away from its rest it keeps: 0 none, 1 as animated, above 1 exaggerated.</summary>
    public float HipSwing = 1;

    /// <summary>How much of the pelvis's sway side to side away from its rest it keeps.</summary>
    public float HipLateral = 1;

    /// <summary>How much of the pelvis's bob up and down away from its rest it keeps.</summary>
    public float HipBob = 1;

    /// <summary>How much of a change to the pelvis's turn the spine turns back, keeping the upper body steady, 0 to 1.</summary>
    public float SpineCompensation = 0.5f;

    /// <summary>How far the spine leans, -1 back to 1 forward, a full lean being 15 degrees.</summary>
    public float SpineLean;

    /// <summary>How far the arms swing with the walk's cycle: 0 not at all, 1 a usual swing.</summary>
    public float ArmSwing;

    /// <summary>How tense the arms are: 0 relaxed and lagging, 0.5 natural, 1 rigid.</summary>
    public float ArmStiffness = 0.5f;

    /// <summary>Which arm swings more: -1 the left, 0 both alike, 1 the right, as when carrying something.</summary>
    public float ArmAsymmetry;

    /// <summary>How wide the feet step: -1 crossing like a catwalk, 0 as animated, 1 wide.</summary>
    public float StepWidth;

    /// <summary>The fewest metres between the feet side to side; 0 lets them cross.</summary>
    public float MinStepSeparation = 0.1f;

    /// <summary>How tense the legs are, how quickly the feet reach their marks, 0 to 1.</summary>
    public float LegStiffness = 0.5f;

    /// <summary>How much the swing and step vary over time: 0 none, 0.1 natural, 0.3 and more drunk or exhausted.</summary>
    public float Randomness = 0.1f;

    /// <summary>How much energy scales the hips, arms and bob: 0.5 tired or sneaking, 1 usual, 1.5 hurrying.</summary>
    public float Energy = 1;

    /// <summary>Takes the values of the other style.</summary>
    public void CopyFrom(LocomotionStyle other)
    {
        Blend(other, other, 0);
    }

    /// <summary>Takes the values a share of the way from <paramref name="from"/> to <paramref name="to"/>, as FVLocomotionStyleData's CreateBlended.</summary>
    public void Blend(LocomotionStyle from, LocomotionStyle to, float share)
    {
        float t = Math.Clamp(share, 0, 1);
        HipSwing = float.Lerp(from.HipSwing, to.HipSwing, t);
        HipLateral = float.Lerp(from.HipLateral, to.HipLateral, t);
        HipBob = float.Lerp(from.HipBob, to.HipBob, t);
        SpineCompensation = float.Lerp(from.SpineCompensation, to.SpineCompensation, t);
        SpineLean = float.Lerp(from.SpineLean, to.SpineLean, t);
        ArmSwing = float.Lerp(from.ArmSwing, to.ArmSwing, t);
        ArmStiffness = float.Lerp(from.ArmStiffness, to.ArmStiffness, t);
        ArmAsymmetry = float.Lerp(from.ArmAsymmetry, to.ArmAsymmetry, t);
        StepWidth = float.Lerp(from.StepWidth, to.StepWidth, t);
        MinStepSeparation = float.Lerp(from.MinStepSeparation, to.MinStepSeparation, t);
        LegStiffness = float.Lerp(from.LegStiffness, to.LegStiffness, t);
        Randomness = float.Lerp(from.Randomness, to.Randomness, t);
        Energy = float.Lerp(from.Energy, to.Energy, t);
    }

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        HipSwing = reader.ReadFloat(data, "hipSwing", HipSwing);
        HipLateral = reader.ReadFloat(data, "hipLateral", HipLateral);
        HipBob = reader.ReadFloat(data, "hipBob", HipBob);
        SpineCompensation = reader.ReadFloat(data, "spineCompensation", SpineCompensation);
        SpineLean = reader.ReadFloat(data, "spineLean", SpineLean);
        ArmSwing = reader.ReadFloat(data, "armSwing", ArmSwing);
        ArmStiffness = reader.ReadFloat(data, "armStiffness", ArmStiffness);
        ArmAsymmetry = reader.ReadFloat(data, "armAsymmetry", ArmAsymmetry);
        StepWidth = reader.ReadFloat(data, "stepWidth", StepWidth);
        MinStepSeparation = reader.ReadFloat(data, "minStepSeparation", MinStepSeparation);
        LegStiffness = reader.ReadFloat(data, "legStiffness", LegStiffness);
        Randomness = reader.ReadFloat(data, "randomness", Randomness);
        Energy = reader.ReadFloat(data, "energy", Energy);
    }
}
