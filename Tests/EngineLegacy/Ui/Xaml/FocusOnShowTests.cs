namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class FocusOnShowTests : IDisposable
{
    private readonly FocusOnShowTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void TheFirstControlInItTakesTheFocusWhenItShows()
    {
        _builder.FocusOutside();

        _builder.ShowPanel();

        _builder.Panel.IsKeyboardFocusWithin.Should().BeTrue();
        _builder.First.IsKeyboardFocused.Should().BeTrue();
    }

    [Fact]
    public void TheFirstControlInItTakesTheFocusWhenItIsAdded()
    {
        _builder.FocusOutside();

        Noesis.Button first = _builder.AddPanel();

        first.IsKeyboardFocused.Should().BeTrue();
    }

    [Fact]
    public void TheFirstControlInItTakesTheFocusWhenTheViewStartsWithItShown()
    {
        _builder.StartWithThePanelShown();

        _builder.First.IsKeyboardFocused.Should().BeTrue();
    }

    [Fact]
    public void AControlMarkedPreferredTakesTheFocusBeforeTheFirst()
    {
        _builder.FocusOutside();
        _builder.PreferSecond();

        _builder.ShowPanel();

        _builder.Second.IsKeyboardFocused.Should().BeTrue("the second is the one chosen, such as the item picked before");
    }

    [Fact]
    public void GivesTheFocusBackWhenItHides()
    {
        _builder.FocusOutside();
        _builder.ShowPanel();

        _builder.HidePanel();

        _builder.Outside.IsKeyboardFocused.Should().BeTrue();
    }

    [Fact]
    public void GivesTheFocusBackWhenItIsRemoved()
    {
        _builder.FocusOutside();
        _builder.AddPanel();

        _builder.RemoveAddedPanel();

        _builder.Outside.IsKeyboardFocused.Should().BeTrue();
    }

    [Fact]
    public void LeavesTheFocusAloneWhenItIsAlreadyInside()
    {
        _builder.ShowPanel();
        _builder.Second.Focus();

        _builder.HidePanel();
        _builder.ShowPanel();

        _builder.Second.IsKeyboardFocused.Should().BeFalse("showing again takes the first control");
        _builder.First.IsKeyboardFocused.Should().BeTrue();
    }
}
