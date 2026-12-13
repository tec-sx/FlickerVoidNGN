namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>A locomotion style: one of <see cref="LocomotionStyle.Presets"/> by name, or values of its own, which win.</summary>
public sealed class StyleChoice
{
    public string Preset { get; set; } = "";

    public LocomotionStyle? Values { get; set; }

    /// <summary>The style chosen: the values, else the preset, else the neutral style.</summary>
    public LocomotionStyle Resolve()
    {
        if (Values is not null)
        {
            return Values;
        }

        if (LocomotionStyle.Presets.TryGetValue(Preset, out LocomotionStyle? preset))
        {
            return preset;
        }

        return new LocomotionStyle();
    }
}
