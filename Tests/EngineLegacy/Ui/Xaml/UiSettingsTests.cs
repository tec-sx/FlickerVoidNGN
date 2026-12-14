using FlickerVoid.EngineLegacy.Runtime.Debugging;
using FlickerVoid.EngineLegacy.Ui.Xaml;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class UiSettingsTests : IDisposable
{
    private readonly UiSettingsTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void SizesTheViewWithinTheSizesTheInterfaceIsMadeFor()
    {
        UiSettings settings = _builder.Build();

        settings.Size.Value = 1.1f;
        settings.Apply(_builder.View);
        float larger = _builder.View.Scale;
        settings.Size.Value = 3;
        settings.Apply(_builder.View);

        larger.Should().BeApproximately(1.1f, 0.0001f);
        _builder.View.Scale.Should().Be(UiSettings.LargestSize);
    }

    [Fact]
    public void SettingsFilesKeepTheSize()
    {
        UiSettings settings = _builder.Build();
        int changes = 0;
        settings.Changed += () => changes++;

        bool set = settings.Size.TrySet("0.9");

        set.Should().BeTrue();
        changes.Should().Be(1);
        _builder.Console.Entries.OfType<ConsoleVariable>().Select(variable => variable.Name).Should().Contain("ui.Size");
    }
}
