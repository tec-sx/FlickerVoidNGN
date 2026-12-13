using System.Text.Json.Serialization;

namespace FlickerVoid.EngineLegacy.Gameplay.Conditions;

/// <summary>Effects applied in order.</summary>
public sealed class EffectList
{
    public List<Effect> Effects { get; set; } = [];

    [JsonIgnore]
    public bool IsEmpty => Effects.Count == 0;

    public void Apply(ConditionContext context)
    {
        foreach (Effect effect in Effects)
        {
            effect.Apply(context);
        }
    }

    public string Describe()
    {
        IEnumerable<string> parts = Effects.Select(static effect => effect.Describe());
        return string.Join(", ", parts);
    }
}
