using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Tests.Selection;

public sealed class EditorSelectionTests
{
    private readonly EditorSelectionTestsBuilder _builder = new EditorSelectionTestsBuilder();

    [Fact]
    public void APickTakesTheNextEntitySelectedAndTheSelectionStays()
    {
        SceneEntity camera = _builder.Make("Camera");
        SceneEntity fox = _builder.Make("Fox");
        _builder.Selection.Select(camera);

        _builder.Selection.BeginPick(_builder.Take);
        _builder.Selection.Select(fox);

        _builder.Picked.Should().Equal(fox);
        _builder.Selection.Selected.Should().BeSameAs(camera);
        _builder.Selection.IsPicking.Should().BeFalse();
        _builder.Selection.Select(fox);
        _builder.Selection.Selected.Should().BeSameAs(fox, "a pick takes one entity only");
    }

    [Fact]
    public void SelectingNothingOrStoppingEndsAPickWithNothing()
    {
        _builder.Selection.BeginPick(_builder.Take);
        _builder.Selection.Select(null);
        _builder.Selection.BeginPick(_builder.Take);
        _builder.Selection.StopPicking();

        _builder.Picked.Should().HaveCount(2);
        _builder.Picked[0].Should().BeNull();
        _builder.Picked[1].Should().BeNull();
        _builder.Selection.IsPicking.Should().BeFalse();
    }
}
