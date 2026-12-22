using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation;

namespace Straylight.Extensions.Gameplay.Character.Styles;

/// <summary>
/// How a character walks, ported from FVLocomotionStyleData and laid over its clips by the locomotion style node: how much of its
/// pelvis's turn, sway and bob it keeps, how its spine counters the pelvis and leans, how far and how stiffly its arms swing, how
/// wide it steps, how much it varies, all scaled by its energy. The defaults change nothing (Unreal's swung the arms, but here
/// the style lies over clips that swing them already); <see cref="Presets"/> are the Unreal project's.
/// </summary>
public sealed class LocomotionStyle : IAnimationData
{
    /// <summary>The styles of the Unreal project's notes, by name.</summary>
    public static IReadOnlyDictionary<string, LocomotionStyle> Presets { get; } = MakePresets();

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
        HipSwing = reader.ReadFloat(data, "hipSwing", HipSwing, 0, 10);
        HipLateral = reader.ReadFloat(data, "hipLateral", HipLateral, 0, 10);
        HipBob = reader.ReadFloat(data, "hipBob", HipBob, 0, 10);
        SpineCompensation = reader.ReadFloat(data, "spineCompensation", SpineCompensation, 0, 1);
        SpineLean = reader.ReadFloat(data, "spineLean", SpineLean, -1, 1);
        ArmSwing = reader.ReadFloat(data, "armSwing", ArmSwing, 0, 10);
        ArmStiffness = reader.ReadFloat(data, "armStiffness", ArmStiffness, 0, 1);
        ArmAsymmetry = reader.ReadFloat(data, "armAsymmetry", ArmAsymmetry, -1, 1);
        StepWidth = reader.ReadFloat(data, "stepWidth", StepWidth, -1, 1);
        MinStepSeparation = reader.ReadFloat(data, "minStepSeparation", MinStepSeparation, 0, 10);
        LegStiffness = reader.ReadFloat(data, "legStiffness", LegStiffness, 0, 1);
        Randomness = reader.ReadFloat(data, "randomness", Randomness, 0, 10);
        Energy = reader.ReadFloat(data, "energy", Energy, 0, 10);
    }

    private static Dictionary<string, LocomotionStyle> MakePresets()
    {
        Dictionary<string, LocomotionStyle> presets = new Dictionary<string, LocomotionStyle>(StringComparer.Ordinal);
        LocomotionStyle masculine = new LocomotionStyle();
        masculine.HipSwing = 0.8f;
        masculine.ArmSwing = 0.8f;
        masculine.StepWidth = 0.2f;
        masculine.ArmStiffness = 0.6f;
        masculine.LegStiffness = 0.6f;
        masculine.Randomness = 0.08f;
        presets.Add("Masculine", masculine);

        LocomotionStyle feminine = new LocomotionStyle();
        feminine.HipSwing = 1.5f;
        feminine.ArmSwing = 1;
        feminine.StepWidth = -0.3f;
        feminine.ArmStiffness = 0.35f;
        feminine.LegStiffness = 0.35f;
        feminine.Randomness = 0.12f;
        presets.Add("Feminine", feminine);

        LocomotionStyle tired = new LocomotionStyle();
        tired.HipSwing = 0.5f;
        tired.ArmSwing = 0.4f;
        tired.ArmStiffness = 0.25f;
        tired.LegStiffness = 0.25f;
        tired.Randomness = 0.15f;
        tired.SpineLean = 0.3f;
        tired.Energy = 0.6f;
        presets.Add("Tired", tired);

        LocomotionStyle drunk = new LocomotionStyle();
        drunk.HipSwing = 1.6f;
        drunk.HipLateral = 1.6f;
        drunk.ArmSwing = 0.3f;
        drunk.StepWidth = 0.3f;
        drunk.ArmStiffness = 0.15f;
        drunk.LegStiffness = 0.15f;
        drunk.Randomness = 0.35f;
        presets.Add("Drunk", drunk);

        LocomotionStyle alert = new LocomotionStyle();
        alert.HipSwing = 0.6f;
        alert.ArmSwing = 0.5f;
        alert.StepWidth = 0.1f;
        alert.ArmStiffness = 0.85f;
        alert.LegStiffness = 0.85f;
        alert.Randomness = 0.05f;
        alert.SpineLean = 0.1f;
        presets.Add("Alert", alert);

        LocomotionStyle military = new LocomotionStyle();
        military.HipSwing = 0.7f;
        military.ArmSwing = 0.9f;
        military.StepWidth = 0.3f;
        military.ArmStiffness = 0.95f;
        military.LegStiffness = 0.95f;
        military.Randomness = 0.02f;
        presets.Add("Military", military);

        return presets;
    }
}
