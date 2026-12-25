namespace Straylight.Framework.Saves;

/// <summary>What happened to a save.</summary>
public enum SaveEventType : byte
{
    Written,
    Loaded,
    Failed,
}
