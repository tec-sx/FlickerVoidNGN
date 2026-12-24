using Straylight.Framework.Elements.Models;

namespace Straylight.Kits.Interface.Tests;

/// <summary>A HUD part of the test's game code: one line.</summary>
public sealed partial class FakePart : ViewModel
{
    public string Line { get; } = "A part of the game's.";
}
