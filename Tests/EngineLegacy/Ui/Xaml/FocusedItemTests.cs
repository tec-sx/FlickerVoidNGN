namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class FocusedItemTests : IDisposable
{
    private readonly FocusedItemTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void HandsTheItemInFocusToTheViewModel()
    {
        FocusedItemTestsBuilder.Item second = _builder.Model.Items[1];

        _builder.Focus(second);

        _builder.Model.Focused.Should().BeSameAs(second);
    }

    [Fact]
    public void FollowsTheFocusFromItemToItem()
    {
        _builder.Focus(_builder.Model.Items[0]);

        _builder.Focus(_builder.Model.Items[2]);

        _builder.Model.Focused.Should().BeSameAs(_builder.Model.Items[2]);
    }

    [Fact]
    public void KeepsTheLastItemWhenTheFocusLeavesThePart()
    {
        _builder.Focus(_builder.Model.Items[0]);

        _builder.Focus(null);

        _builder.Model.Focused.Should().BeSameAs(_builder.Model.Items[0], "the card shows the last row in focus while the focus is away");
    }
}
