using Straylight.Engine.Managers.Input;
using Straylight.Tests;

namespace Straylight.Extensions.Interface.Debug.Tests;

public sealed class DebugExtensionTests : IDisposable
{
    private readonly DebugExtensionTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ListsItsWindowsUnderTheirMenus()
    {
        _builder.Build();

        _builder.Extension.Name.Should().Be("Debug");
        _builder.Page.Windows.Should().HaveCount(4);
        _builder.Page.Windows[0].Title.Should().Be("Frame");
        _builder.Page.Windows[0].Menu.Should().Be("Engine");
        _builder.Page.Windows[1].Title.Should().Be("Memory");
        _builder.Page.Windows[1].Menu.Should().Be("Engine");
        _builder.Page.Windows[2].Title.Should().Be("Animation");
        _builder.Page.Windows[2].Menu.Should().Be("Framework");
        _builder.Page.Windows[3].Title.Should().Be("Interface");
        _builder.Page.Windows[3].Menu.Should().Be("Framework");
    }

    [Fact]
    public void BuildsNothingWithoutGraphicsToDrawOn()
    {
        _builder.Shown().Build();

        _builder.Run();

        _builder.Page.Visible.Should().BeTrue();
        _builder.Page.HasDrawData.Should().BeFalse("with no view there is no size to lay the page out at");
        _builder.Extension.Pass.Should().BeNull();
    }

    [Fact]
    public void F1ShowsAndHidesThePage()
    {
        _builder.Build();
        _builder.Run();
        bool before = _builder.Page.Visible;

        _builder.Tap(Key.F1);
        bool shown = _builder.Page.Visible;
        _builder.Tap(Key.F1);

        before.Should().BeFalse();
        shown.Should().BeTrue();
        _builder.Page.Visible.Should().BeFalse();
    }

    [Fact]
    public void CountsTheFramesRateByRealSeconds()
    {
        _builder.Build();

        _builder.Run(10);

        _builder.Page.FrameMilliseconds.Should().BeApproximately(20, 0.01f);
        _builder.Page.FramesPerSecond.Should().BeApproximately(50, 0.01f);
    }

    [Fact]
    public void WithGraphicsDrawsTheShownPageOverTheMainView()
    {
        _builder.WithGraphics().Shown().Build();
        _builder.Page.Windows[3].Title.Should().Be("Sound");
        _builder.Page.Windows[3].IsOpen = true;
        _builder.Page.Windows[4].Title.Should().Be("Interface");
        _builder.Page.Windows[4].IsOpen = true;

        _builder.Run(3);

        _builder.Page.HasDrawData.Should().BeTrue();
        _builder.Page.DrawData.CmdListsCount.Should().BeGreaterThan(0, "the bar and the open frame window");
        _builder.Extension.Pass.Should().NotBeNull();
        _builder.Extension.Pass!.Textures.Should().BeGreaterThan(0, "the font atlas went up");
        _builder.Errors().Should().Be(0);
    }

    [Fact]
    public void AShownPageMakesNothingEachFrame()
    {
        _builder.WithGraphics().Shown().Build();
        for (int i = 0; i < _builder.Page.Windows.Count; i++)
        {
            _builder.Page.Windows[i].IsOpen = true;
        }

        _builder.Run(60);
        long made = Allocations.Least(() => _builder.Run(100));

        made.Should().Be(0);
    }

    [Fact]
    public void WithGraphicsAHiddenPageIsNotBuilt()
    {
        _builder.WithGraphics().Build();

        _builder.Run(2);

        _builder.Page.HasDrawData.Should().BeFalse();
        _builder.Extension.Pass!.Textures.Should().Be(0);
    }

    [Fact]
    public void AShownPageLeavesTheGameItsKeys()
    {
        _builder.WithGraphics().Shown().Build();

        _builder.Run(5);

        _builder.Page.HasDrawData.Should().BeTrue();
        _builder.Game.Input!.KeyboardCaptured.Should().BeFalse("no text field of the page has the focus");
    }
}
