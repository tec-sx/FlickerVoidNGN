using System;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes.Rolls;

/// <summary>
/// A question asked of a person's number (<c>"type": "check"</c>): the attribute and the bonuses that hold, and the dice, must reach the
/// difficulty, to which the target's own attribute may be added (<c>against</c>). With no dice it is a threshold. With
/// <c>extremes</c> the lowest roll always fails and the highest always passes.
/// </summary>
public sealed class CheckDefinition : Definition
{
    public const int MostDice = 4;
    public const int MostSides = 100;

    public DefinitionRef<AttributeDefinition> Attribute = new DefinitionRef<AttributeDefinition>();

    [EditRange(0, MostDice)]
    public int Dice = 2;

    [EditRange(2, MostSides)]
    public int Sides = 6;

    [EditRange(-AttributeDefinition.MostNumber, AttributeDefinition.MostNumber)]
    public float Difficulty;

    public DefinitionRef<AttributeDefinition> Against = new DefinitionRef<AttributeDefinition>();
    public bool Extremes;
    public CheckAgainType Again;
    public CheckBonus[] Bonuses = Array.Empty<CheckBonus>();

    public override void OnLoaded(DefinitionLibrary library)
    {
        if (Attribute.IsNone)
        {
            library.Tell(this, "it names no attribute, so only its bonuses and its dice count.");
        }

        Ranges.Cut(library, this, "dice", ref Dice, 0, MostDice);
        Ranges.Cut(library, this, "sides", ref Sides, 2, MostSides);
        Ranges.Cut(library, this, "difficulty", ref Difficulty, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
        for (int i = 0; i < Bonuses.Length; i++)
        {
            Ranges.Cut(library, this, "value", ref Bonuses[i].Value, -1000, 1000);
            Ranges.Cut(library, this, "advantage", ref Bonuses[i].Advantage, -1, 1);
        }
    }
}
