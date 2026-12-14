using System;

namespace Straylight.Framework.Rules;

/// <summary>Effects applied in order.</summary>
public sealed class EffectList
{
    public static readonly EffectList Empty = new EffectList();

    public Effect[] Effects = Array.Empty<Effect>();

    public void Apply(in RuleContext context)
    {
        Effect[] effects = Effects;
        for (int i = 0; i < effects.Length; i++)
        {
            effects[i].Apply(in context);
        }
    }
}
