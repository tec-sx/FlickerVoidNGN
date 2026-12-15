using System.Numerics;
using AwesomeAssertions;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>The pointer and the keys light the same control: moving over one hands it the focus where pointer focus is on.</summary>
public sealed class PointerFocusTests
{
    [Fact]
    public void HandsTheFocusToTheControlThePointerMovesOver()
    {
        using PointerFocusTestsBuilder builder = new PointerFocusTestsBuilder();

        builder.MoveTo(new Vector2(100, 90));

        builder.Second.IsKeyboardFocused.Should().BeTrue();
    }

    [Fact]
    public void LeavesTheFocusAloneWhereItIsOff()
    {
        using PointerFocusTestsBuilder builder = new PointerFocusTestsBuilder();
        builder.Off();

        builder.MoveTo(new Vector2(100, 90));

        builder.Second.IsKeyboardFocused.Should().BeFalse();
    }
}
