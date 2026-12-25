using System;

namespace Straylight.Framework.Saves;

/// <summary>What a list of saves shows, read from a save's header alone.</summary>
public struct SaveInfo
{
    public string Slot;
    public SaveKindType Kind;

    /// <summary>When it was written, in universal time.</summary>
    public DateTime Written;

    public double PlaySeconds;

    /// <summary>What the game was about then, such as the quest followed.</summary>
    public string About;

    /// <summary>The main scene's path then.</summary>
    public string Scene;
}
