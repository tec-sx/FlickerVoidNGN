using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;

using Straylight.Editor.Inspector;

namespace Straylight.Editor.Tests.Controls;

public sealed class DragNumberBoxTests
{
    private readonly DragNumberBoxTestsBuilder _builder = new DragNumberBoxTestsBuilder();

    [Fact]
    public async Task InvalidTypingDoesNotWriteAndEscapeDoesNotCommitRoundedText()
    {
        await HeadlessEditor.Session.Dispatch(CheckTyping, CancellationToken.None);
    }

    private void CheckTyping()
    {
        _builder.Show();
        DragNumberBox box = _builder.Box;
        try
        {
            box.Focus();
            box.SelectAll();
            _builder.Window.KeyTextInput("1e999");
            box.Classes.Should().Contain("invalid");
            _builder.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            _builder.Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            box.Classes.Should().NotContain("invalid");
            box.Value.Should().Be(1.123456);
            box.SelectAll();
            _builder.Window.KeyTextInput("2.37589");
            _builder.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            _builder.Window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            box.Value.Should().Be(2.37589);
        }
        finally
        {
            _builder.Window.Close();
        }
    }

    [Fact]
    public async Task OnlyTheGripScrubsAndEscapeRestoresTheExactValue()
    {
        await HeadlessEditor.Session.Dispatch(CheckGesture, CancellationToken.None);
    }

    private void CheckGesture()
    {
        _builder.Show();
        DragNumberBox box = _builder.Box;
        try
        {
            Control grip = (Control)box.InnerLeftContent!;
            grip.Bounds.Height.Should().BeGreaterThanOrEqualTo(19);
            grip.Bounds.Width.Should().BeGreaterThanOrEqualTo(24);
            box.Focus();
            _builder.Start(182);
            _builder.Window.MouseMove(new Point(100, 15), RawInputModifiers.LeftMouseButton);
            _builder.Release(100);
            box.Value.Should().Be(1.123456);
            box.SelectedText.Should().NotBeNullOrEmpty();
            _builder.Start(10);
            _builder.Window.MouseMove(new Point(20, 15));
            box.Value.Should().BeApproximately(2.123456, 0.000001);
            _builder.Window.MouseMove(new Point(30, 15), RawInputModifiers.Shift);
            box.Value.Should().BeApproximately(2.223456, 0.000001);
            _builder.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            _builder.Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            _builder.Release(30);
            box.Value.Should().Be(1.123456);
            _builder.Start(10);
            _builder.Window.MouseMove(new Point(20, 15));
            _builder.Release(20);
            box.Value.Should().BeApproximately(2.123456, 0.000001);
        }
        finally
        {
            _builder.Window.Close();
        }
    }
}
