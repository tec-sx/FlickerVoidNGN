using System;

namespace Straylight.Framework.Rules;

/// <summary>Effects applied in order.</summary>
public sealed class EffectList
{
    public static readonly EffectList Empty = new EffectList();

    public Effect[] Effects = Array.Empty<Effect>();

    private readonly EffectDepth _depth;
    private readonly string _type;

    public EffectList()
        : this(new EffectDepth(), string.Empty)
    {
    }

    /// <summary>A list read from a file, its first effect of the type.</summary>
    internal EffectList(EffectDepth depth, string type)
    {
        _depth = depth;
        _type = type;
    }

    /// <summary>In order. Lists that apply each other in a ring are stopped and told of.</summary>
    public void Apply(in RuleContext context)
    {
        Effect[] effects = Effects;
        if (effects.Length == 0)
        {
            return;
        }

        _depth.Enter(_type);
        try
        {
            for (int i = 0; i < effects.Length && !_depth.IsLooping; i++)
            {
                effects[i].Apply(in context);
            }
        }
        finally
        {
            _depth.Leave();
        }
    }
}
