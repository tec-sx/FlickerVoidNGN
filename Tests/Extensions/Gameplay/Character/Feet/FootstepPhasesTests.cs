using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Tests.BlendSpaces;

namespace Straylight.Extensions.Gameplay.Character.Tests.Feet;

public sealed class FootstepPhasesTests
{
    private const string Walk = "Walk.slclip";
    private const string Run = "Run.slclip";

    private readonly BlendSpaceTestsBuilder _builder = new();

    [Fact]
    public void PhaseSyncMatchesTheClipsFootstepsSoTheirFeetLandTogether()
    {
        Clip walk = new ClipFootstepsTestsBuilder()
            .WithPlants(static time => time < 0.21f || time > 0.79f, static time => time > 0.29f && time < 0.69f)
            .Build();
        Clip run = new ClipFootstepsTestsBuilder().WithFrames(16)
            .WithPlants(static time => time > 0.19f && time < 0.26f, static time => time > 0.29f && time < 0.46f)
            .Build();
        _builder.Types.RegisterPhases(BlendSpaceFile.Footsteps, new FootstepPhases());
        _builder.WithAxis("Lean").WithClip(Walk, walk).WithClip(Run, run).WithExample(Walk, 0).WithExample(Run, 1);
        _builder.File.Sync = BlendSpaceSync.Phase;

        BlendSpace space = _builder.Build();

        space.GetTime(0, 0).Should().BeApproximately(0.8f, 1e-4f);
        space.GetTime(0, 0.25f).Should().BeApproximately(0.05f, 1e-4f);
        space.GetTime(0, 0.5f).Should().BeApproximately(0.3f, 1e-4f);
        space.GetTime(1, 0).Should().BeApproximately(0.2f, 1e-4f);
        space.GetTime(1, 0.5f).Should().BeApproximately(0.3f, 1e-4f);
        space.GetTime(1, 0.6f).Should().BeApproximately(0.38f, 1e-4f);
        space.GetPhase(1, 0.38f).Should().BeApproximately(0.6f, 1e-4f);
        space.GetPhase(0, 0.05f).Should().BeApproximately(0.25f, 1e-4f);
    }
}
