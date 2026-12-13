using System.Numerics;

using Silk.NET.Input;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class XamlViewTests : IDisposable
{
    private const string Panel = """
        <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <Border Width="400" Height="200" Background="Red" HorizontalAlignment="Left" VerticalAlignment="Top" />
        </Grid>
        """;

    private const string TextField = """
        <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    HorizontalAlignment="Left" VerticalAlignment="Top">
          <TextBox x:Name="Field" Width="200" />
          <Button x:Name="First" Width="200" Height="60" Content="First" />
        </StackPanel>
        """;

    private readonly XamlViewTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ScalesItsLayoutToFitTheWindow()
    {
        _builder.WithXaml(Panel).WithSize(960, 540);
        _builder.View.LayoutSize = new Vector2(1920, 1080);

        _builder.Input.MoveMouse(new Vector2(190, 90));
        _builder.Frame();
        bool inside = _builder.View.CapturesPointer;
        _builder.Input.MoveMouse(new Vector2(210, 110));
        _builder.Frame();
        bool outside = _builder.View.CapturesPointer;

        _builder.View.Scale.Should().Be(0.5f);
        inside.Should().BeTrue("the panel 400 by 200 covers 200 by 100 pixels at half scale");
        outside.Should().BeFalse();
    }

    [Fact]
    public void ScalesByTheSmallerSideAndTheInterfaceSize()
    {
        _builder.WithXaml(Panel).WithSize(1920, 540);

        _builder.View.LayoutSize = new Vector2(1920, 1080);
        _builder.View.SizeFactor = 1.5f;

        _builder.View.Scale.Should().Be(0.75f);
    }

    [Fact]
    public void FollowsTheWindowsSizeWithItsScale()
    {
        _builder.WithXaml(Panel).WithSize(960, 540);
        _builder.View.LayoutSize = new Vector2(1920, 1080);

        _builder.View.Resize(3840, 2160);

        _builder.View.Scale.Should().Be(2);
    }

    [Fact]
    public void LaysOutInPixelsWithoutALayoutSize()
    {
        _builder.WithXaml(Panel);

        _builder.Input.MoveMouse(new Vector2(390, 190));
        _builder.Frame();

        _builder.View.Scale.Should().Be(1);
        _builder.View.CapturesPointer.Should().BeTrue();
    }

    [Fact]
    public void MovesTheFocusWithTheNavigateActionInItsContexts()
    {
        _builder.WithNavigation();
        _builder.Actions.Enter(XamlViewTestsBuilder.Menu);
        _builder.Find<Noesis.Button>("First").Focus();

        _builder.Input.PressKey(Key.S);
        _builder.Frame();

        _builder.Focused.Should().Be("Second");
    }

    [Fact]
    public void MovesTheFocusAgainWhileADirectionIsHeld()
    {
        _builder.WithNavigation();
        _builder.Actions.Enter(XamlViewTestsBuilder.Menu);
        _builder.Find<Noesis.Button>("First").Focus();

        _builder.Input.PressKey(Key.Down);
        _builder.Frame();
        _builder.Frame(0.3f);
        string? beforeTheDelay = _builder.Focused;
        _builder.Frame(0.15f);

        beforeTheDelay.Should().Be("Second");
        _builder.Focused.Should().Be("Third");
    }

    [Fact]
    public void LeavesTheFocusAloneOutsideItsContexts()
    {
        _builder.WithNavigation();
        _builder.Find<Noesis.Button>("First").Focus();

        _builder.Input.PressKey(Key.S);
        _builder.Frame();

        _builder.Focused.Should().Be("First", "in the world the same keys move the player");
    }

    [Fact]
    public void AcceptPressesTheButtonInFocus()
    {
        _builder.WithNavigation();
        _builder.Actions.Enter(XamlViewTestsBuilder.Menu);
        _builder.Find<Noesis.Button>("Second").Focus();

        _builder.Input.PressKey(Key.Enter);
        _builder.Frame();
        _builder.Input.ReleaseKey(Key.Enter);
        _builder.Frame();

        _builder.Clicks["Second"].Should().Be(1);
        _builder.Clicks["First"].Should().Be(0);
    }

    [Fact]
    public void SendsTheControlsNoKeysOfItsOwn()
    {
        _builder.Find<Noesis.Button>("First").Focus();

        _builder.Input.PressKey(Key.Enter);
        _builder.Input.PressKey(Key.Space);
        _builder.Frame();
        _builder.Input.ReleaseKey(Key.Enter);
        _builder.Input.ReleaseKey(Key.Space);
        _builder.Frame();

        _builder.Clicks["First"].Should().Be(0, "keys act through the game's actions, or they would act twice");
        _builder.View.CapturesKeyboard.Should().BeFalse();
    }

    [Fact]
    public void HandsKeysAndTextToATextBoxInFocusAndTakesTheKeyboard()
    {
        _builder.WithXaml(TextField).WithNavigation();
        _builder.Actions.Enter(XamlViewTestsBuilder.Menu);
        Noesis.TextBox field = _builder.Find<Noesis.TextBox>("Field");
        field.Focus();
        _builder.Frame();

        _builder.Input.TypeText('a');
        _builder.Input.TypeText('s');
        _builder.Input.PressKey(Key.S);
        _builder.Frame();
        _builder.Input.PressKey(Key.Backspace);
        _builder.Frame();

        field.Text.Should().Be("a");
        _builder.Focused.Should().Be("Field", "S is typed, not a move");
        _builder.View.CapturesKeyboard.Should().BeTrue();
    }
}
