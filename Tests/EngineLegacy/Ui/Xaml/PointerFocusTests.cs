using System.Numerics;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class PointerFocusTests : IDisposable
{
    private readonly PointerFocusTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void HandsTheFocusToTheControlThePointerMovesOver()
    {
        _builder.MoveTo(new Vector2(100, 90));

        _builder.Second.IsKeyboardFocused.Should().BeTrue();
    }

    [Fact]
    public void LeavesTheFocusAloneWhereItIsOff()
    {
        _builder.Off();

        _builder.MoveTo(new Vector2(100, 90));

        _builder.Second.IsKeyboardFocused.Should().BeFalse();
    }
}
