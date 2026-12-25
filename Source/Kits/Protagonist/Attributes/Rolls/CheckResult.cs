namespace Straylight.Kits.Attributes.Rolls;

/// <summary>How a check went: what was reached (the number, its bonuses and the dice) against the difficulty.</summary>
public struct CheckResult
{
    public bool Passed;

    /// <summary>The outcome was kept from before, and nothing was rolled.</summary>
    public bool WasKept;

    public float Total;
    public float Difficulty;

    /// <summary>The sum of the dice, of the roll that counted; 0 with none.</summary>
    public int Dice;

    /// <summary>Which try it was, from 1; 0 for a threshold.</summary>
    public int Attempt;
}
