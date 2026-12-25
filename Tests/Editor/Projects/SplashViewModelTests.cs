using Straylight.Editor.Persistence.Projects;
using Straylight.Editor.Projects;

namespace Straylight.Editor.Tests.Projects;

public sealed class SplashViewModelTests
{
    private readonly SplashViewModelTestsBuilder _builder = new();

    [Fact]
    public void ShowsWhatTheBuildIsDoingAndHowFarItCame()
    {
        SplashViewModel splash = _builder.Build();

        splash.Show(new BuildProgress(9, 27, "Building Straylight.Framework"));

        splash.Status.Should().Be("Building Straylight.Framework");
        splash.Percent.Should().BeApproximately(33.3, 0.1);
        splash.IsIndeterminate.Should().BeFalse();
    }

    [Fact]
    public void TheBarHasNoEndUntilTheBuildCountsItsProjects()
    {
        SplashViewModel splash = _builder.Build();

        splash.Show(new BuildProgress(0, 0, "Reading the projects Hollow.Launcher builds"));

        splash.IsIndeterminate.Should().BeTrue();
    }

    [Fact]
    public void StartsWithWhatOpeningDoesFirst()
    {
        SplashViewModel splash = _builder.Build();

        splash.Status.Should().Be("Opening Hollow");
        splash.IsIndeterminate.Should().BeTrue();
    }
}
