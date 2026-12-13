using FlickerVoid.EngineLegacy.Platform.Windowing;
using FlickerVoid.EngineLegacy.Runtime.Debugging;

using Silk.NET.Maths;

namespace FlickerVoid.EngineLegacy.Platform.Tests.Windowing;

public sealed class WindowSettingsTests
{
    private readonly WindowSettingsTestsBuilder _builder = new();

    [Fact]
    public void ShowsTheWindowAsTheVariablesSay()
    {
        WindowSettings settings = _builder.Build();
        settings.Mode.Value = WindowMode.Fullscreen;
        settings.Size.Value = new WindowSize(1920, 1080);

        settings.Apply(_builder.Window);

        _builder.Window.Received().SetMode(WindowMode.Fullscreen, new Vector2D<int>(1920, 1080));
    }

    [Fact]
    public void SettingsFilesKeepTheModeAndTheSizeAsText()
    {
        WindowSettings settings = _builder.Build();

        bool mode = settings.Mode.TrySet("borderless");
        bool size = settings.Size.TrySet("2560x1440");

        mode.Should().BeTrue();
        size.Should().BeTrue();
        settings.Mode.Text.Should().Be("Borderless");
        settings.Size.Text.Should().Be("2560x1440");
        _builder.Console.Entries.OfType<ConsoleVariable>().Select(variable => variable.Name).Should().Contain(["window.Mode", "window.Size"]);
    }

    [Fact]
    public void TakesASizeOnlyWhenItIsOne()
    {
        WindowSettings settings = _builder.Build();

        bool word = settings.Size.TrySet("big");
        bool empty = settings.Size.TrySet("0x720");
        bool spaced = settings.Size.TrySet("1920 × 1080");

        word.Should().BeFalse();
        empty.Should().BeFalse();
        spaced.Should().BeTrue();
        settings.Size.Value.Should().Be(new WindowSize(1920, 1080));
    }

    [Fact]
    public void SaysWhenEitherChanges()
    {
        WindowSettings settings = _builder.Build();
        int changes = 0;
        settings.Changed += () => changes++;

        settings.Mode.Value = WindowMode.Borderless;
        settings.Size.Value = new WindowSize(800, 600);

        changes.Should().Be(2);
    }
}
