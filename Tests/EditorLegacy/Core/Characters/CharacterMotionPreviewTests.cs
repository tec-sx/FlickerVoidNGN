using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Animators;

namespace FlickerVoid.EditorLegacy.Core.Tests.Characters;

public sealed class CharacterMotionPreviewTests : IDisposable
{
    private readonly CharacterMotionPreviewTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void PlaysTheTakeAtTheTimeThroughTheFilesJiggleChainsAsEdited()
    {
        for (int frame = 0; frame < 30; frame++)
        {
            _builder.PlayFrame(frame / 60f).Should().BeTrue();
        }

        Animator animator = _builder.World.Get<Animator>(_builder.Entity);
        animator.Character.Should().Be(CharacterMotionPreviewTestsBuilder.Path);
        animator.Plays[Animator.FullBody].Should().Be("Slider.glb#Slide");
        _builder.Animation.Library!.FindCharacter(CharacterMotionPreviewTestsBuilder.Path).Should().BeSameAs(_builder.File);
        Vector3 bone = _builder.Bone();
        Vector3.Distance(bone, new Vector3(30 / 60f, 1, 0)).Should().BeGreaterThan(0.02f, "the root swings behind the bone it carries");
        _builder.Animation.FindInstance(_builder.Entity)!.Cuts.Should().Be(0, "the take played on with the dock");
    }

    [Fact]
    public void HoldsTheTakeAtTheTimeWhilePausedTheChainsStartingAgainThere()
    {
        _builder.PlayFrame(0.6f);
        _builder.PlayFrame(0.25f, playing: false);
        _builder.PlayFrame(0.25f, playing: false);
        _builder.PlayFrame(0.25f, playing: false);

        Vector3.Distance(_builder.Bone(), new Vector3(0.25f, 1, 0)).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void LeavesACharacterWithoutJiggleChainsToItsTakeAndStopsGivingTheFile()
    {
        _builder.PlayFrame(0.1f);
        _builder.File.Jiggle.Clear();

        bool plays = _builder.PlayFrame(0.2f);

        plays.Should().BeFalse();
        _builder.World.Has<Animator>(_builder.Entity).Should().BeFalse();
        _builder.Animation.Library!.FindCharacter(CharacterMotionPreviewTestsBuilder.Path).Should().BeNull("the file isn't saved");
    }
}
