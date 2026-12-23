namespace Straylight.Kits.Attributes.Rolls;

/// <summary>What is remembered of a check: how often it was tried, how it went last, and how the number stood against the difficulty as it failed.</summary>
internal struct CheckRecord
{
    public int Attempts;
    public CheckStateType State;
    public float MarginAtFailure;
}
