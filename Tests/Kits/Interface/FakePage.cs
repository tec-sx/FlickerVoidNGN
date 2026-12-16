using Straylight.Framework.Interface.UI.Menus;

namespace Straylight.Kits.Interface.Tests;

/// <summary>A page of the test's game code: one line, and how often the hub showed it.</summary>
public sealed class FakePage : MenuContent
{
    public string Line { get; } = "A page of the game's.";

    public int Shows { get; private set; }

    public override void Show()
    {
        Shows++;
    }
}
