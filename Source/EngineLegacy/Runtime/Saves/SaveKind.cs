namespace FlickerVoid.EngineLegacy.Runtime.Saves;

/// <summary>Who wrote a save: the player in a slot they chose, the quick save key, or the game itself at a checkpoint.</summary>
public enum SaveKind
{
    Manual,
    Quick,
    Automatic,
}
