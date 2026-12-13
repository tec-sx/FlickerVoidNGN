using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Characters;

public sealed class PlacedCharacterTests : IDisposable
{
    private readonly PlacedCharacterTestsBuilder _builder = new();

    [Fact]
    public void AttachingDrawsTheBodyItsFileNamesPlayingItsTakes()
    {
        _builder.WithFile("Walker.fvcharacter", """{ "parts": { "Body": { "kind": "Skin", "mesh": "Walker.glb" } } }""");

        Entity walker = _builder.Place("Walker.fvcharacter");

        Entity body = _builder.Body(walker);
        _builder.World.Get<MeshRenderer>(body).Mesh.Should().Be("Walker.glb");
        _builder.World.Has<MeshAnimator>(body).Should().BeTrue();
    }

    [Fact]
    public void AttachingPlaysTheSetupItsFileNamesOnTheBodyWithItsTakes()
    {
        _builder.WithFile("Walker.fvcharacter", """{ "setup": "Walker.fvanim", "parts": { "Body": { "kind": "Skin", "mesh": "Walker.glb" } } }""");

        Entity walker = _builder.Place("Walker.fvcharacter");

        Entity body = _builder.Body(walker);
        _builder.World.Has<MeshAnimator>(body).Should().BeFalse();
        Animator animator = _builder.World.Get<Animator>(body);
        animator.Character.Should().Be("Walker.fvcharacter");
        animator.Setup.Should().BeEmpty("the character file names it");
        animator.Plays.Should().Equal(new Dictionary<string, string> { [Animator.FullBody] = "Walker.glb" });
    }

    [Fact]
    public void AChangedFileDrawsItsNewBody()
    {
        _builder.WithFile("Walker.fvcharacter", """{ "parts": { "Body": { "kind": "Skin", "mesh": "Walker.glb" } } }""");
        Entity walker = _builder.Place("Walker.fvcharacter");

        _builder.WithFile("Walker.fvcharacter", """{ "parts": { "Body": { "kind": "Skin", "mesh": "Runner.glb" } } }""");
        _builder.NotifyChanged("Walker.fvcharacter");

        _builder.World.Get<MeshRenderer>(_builder.Body(walker)).Mesh.Should().Be("Runner.glb");
    }

    [Fact]
    public void AttachingTakesTheBodyOfWhatTheFileExtends()
    {
        _builder.WithFile("Base.fvcharacter", """{ "parts": { "Body": { "kind": "Skin", "mesh": "Base.glb" } } }""");
        _builder.WithFile("Guard.fvcharacter", """{ "extends": "Base.fvcharacter" }""");

        Entity guard = _builder.Place("Guard.fvcharacter");

        _builder.World.Get<MeshRenderer>(_builder.Body(guard)).Mesh.Should().Be("Base.glb");
    }

    [Fact]
    public void AMissingFileDrawsNothing()
    {
        Entity nobody = _builder.Place("Nobody.fvcharacter");

        _builder.Body(nobody).Should().Be(Entity.Null);
    }

    [Fact]
    public void DetachingTakesTheBodyOff()
    {
        _builder.WithFile("Walker.fvcharacter", """{ "parts": { "Body": { "kind": "Skin", "mesh": "Walker.glb" } } }""");
        Entity walker = _builder.Place("Walker.fvcharacter");
        Entity body = _builder.Body(walker);

        _builder.Stop(walker);

        _builder.World.IsAlive(body).Should().BeFalse();
    }

    public void Dispose() => _builder.Dispose();
}
