using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>A parameter a setup declares: the value it starts at and, when it has one, the binding that fills it from the world.</summary>
public sealed class SetupParameter : IAnimationData
{
    public float Default;

    public ParameterBinding? Binding;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Default = reader.ReadFloat(data, "default", Default);
        Binding = reader.ReadOptionalObject(data, "binding", Binding);
    }
}
