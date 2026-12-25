namespace Straylight.Kits.Abilities;

/// <summary>What somebody has spent of an ability: its uses, and the world hour before which it can't be used again.</summary>
internal struct AbilitySpent
{
    public int Uses;
    public double ReadyAtHour;
}
