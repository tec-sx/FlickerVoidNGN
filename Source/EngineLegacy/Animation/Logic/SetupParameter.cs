namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>A parameter a setup declares: the value it starts at and, when it has one, the binding that fills it from the world.</summary>
public sealed class SetupParameter
{
    public float Default { get; set; }

    public ParameterBinding? Binding { get; set; }
}
