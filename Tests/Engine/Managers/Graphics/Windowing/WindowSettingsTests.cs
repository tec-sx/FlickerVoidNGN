using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Managers.Graphics.Tests;

public sealed class WindowSettingsTests
{
    [Fact]
    public void SettingsFilesKeepTheModeAndTheSizeAsText()
    {
        WindowSettings settings = new WindowSettings(WindowMode.Windowed, new WindowSize(1280, 720));
        ConfigurationManager configuration = new ConfigurationManager(new Log(new LogOptions()).Category("Configuration"));
        settings.Register(configuration);

        bool mode = settings.Mode.TrySet("borderless");
        bool size = settings.Size.TrySet("2560x1440");

        mode.Should().BeTrue();
        size.Should().BeTrue();
        settings.Mode.Text.Should().Be("Borderless");
        settings.Size.Text.Should().Be("2560x1440");
        settings.CurrentMode.Should().Be(WindowMode.Borderless);
        settings.CurrentSize.Should().Be(new WindowSize(2560, 1440));
        configuration.FindVariable("window.Mode").Should().BeSameAs(settings.Mode);
        configuration.FindVariable("window.Size").Should().BeSameAs(settings.Size);
    }

    [Fact]
    public void StartsAtTheSizeTheWindowOpenedAt()
    {
        WindowSettings settings = new WindowSettings(WindowMode.Fullscreen, new WindowSize(1920, 1080));

        settings.Size.Text.Should().Be("1920x1080");
        settings.CurrentMode.Should().Be(WindowMode.Fullscreen);
        settings.CurrentSize.Should().Be(new WindowSize(1920, 1080));
    }

    [Fact]
    public void KeepsTheLastSizeWhenATextIsNoSize()
    {
        WindowSettings settings = new WindowSettings(WindowMode.Windowed, new WindowSize(1280, 720));

        settings.Size.TrySet("big");
        WindowSize afterWord = settings.CurrentSize;
        settings.Size.TrySet("1920 × 1080");

        afterWord.Should().Be(new WindowSize(1280, 720));
        settings.CurrentSize.Should().Be(new WindowSize(1920, 1080));
    }

    [Fact]
    public void SaysWhenEitherChanges()
    {
        WindowSettings settings = new WindowSettings(WindowMode.Windowed, new WindowSize(1280, 720));
        int changes = 0;
        settings.Changed += () => changes++;

        settings.Mode.TrySet("Borderless");
        settings.Size.TrySet("800x600");

        changes.Should().Be(2);
    }
}
