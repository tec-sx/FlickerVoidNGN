using System.Text.Json;
using Straylight.Framework.Gameplay.Animation;

namespace Straylight.Extensions.Gameplay.Character.Styles;

/// <summary>A locomotion style: one of <see cref="LocomotionStyle.Presets"/> by name, or values of its own, which win.</summary>
public sealed class StyleChoice : IAnimationData
{
    public string Preset = "";

    public LocomotionStyle? Values;

    /// <summary>The style chosen: the values, else the preset, else the neutral style.</summary>
    public LocomotionStyle Resolve()
    {
        if (Values is not null)
        {
            return Values;
        }

        LocomotionStyle? preset;
        if (LocomotionStyle.Presets.TryGetValue(Preset, out preset))
        {
            return preset;
        }

        return new LocomotionStyle();
    }

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Preset = reader.ReadString(data, "preset", Preset);
        if (Preset.Length > 0 && !LocomotionStyle.Presets.ContainsKey(Preset))
        {
            reader.Problem("preset " + Preset + " is no style, so the character walks as animated.");
        }

        Values = reader.ReadOptionalObject(data, "values", Values);
    }
}
