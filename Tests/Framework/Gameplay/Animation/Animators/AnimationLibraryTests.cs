using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;

namespace Straylight.Framework.Gameplay.Animation.Tests.Animators;

public sealed class AnimationLibraryTests : IDisposable
{
    private const string Walk = "Animations/Walk.slclip";

    private readonly AnimationManagerTestsBuilder _builder = new AnimationManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AChangedBlendSpaceOrSetupKeepsTheClipsReadAndAChangedClipForgetsThem()
    {
        _builder.WithClip(Walk, clip => clip.WithFrames(31).WithSwing("leg_l", Vector3.UnitX, 0.5f, 1));
        AnimationLibrary library = _builder.Build().Library;
        Clip? read = library.FindClip(Walk);

        Changed("Animations/Move.slblend");
        Changed("Animations/Hero.slanim");
        Clip? kept = library.FindClip(Walk);
        int version = library.Version;
        Changed(Walk + AnimationLibrary.BuiltClipSuffix);
        Clip? again = library.FindClip(Walk);

        read.Should().NotBeNull();
        kept.Should().BeSameAs(read);
        version.Should().Be(2, "whoever plays a blend space or setup binds it again");
        again.Should().NotBeNull().And.NotBeSameAs(read);
    }

    [Fact]
    public void IgnoresAChangedFileOfNoKindItReads()
    {
        AnimationLibrary library = _builder.Build().Library;

        Changed("Textures/Wall.png");

        library.Version.Should().Be(0);
    }

    private void Changed(string path)
    {
        _builder.NotifyChanged(path);
        _builder.Resources.DeliverChanges();
    }

    [Theory]
    [InlineData("Bad.glb", "Bad.slrig", "FPIR and more")]
    [InlineData("Bad.glb#Walk", "Bad.slrig", "")]
    public void AnActorWhoseFilesAreDamagedStandsUnposedAndIsToldOnce(string plays, string file, string text)
    {
        _builder.WithFile(file, text);
        AnimationManager animation = _builder.Build();
        Entity hero = _builder.Actor(AnimationManagerTestsBuilder.Plays("Bad.glb", plays));

        _builder.Frame(0.1f);
        int read = animation.Statistics.FilesRead;
        _builder.Frame(0.1f);

        animation.Animators.GetModel(hero).Length.Should().Be(0);
        read.Should().Be(1);
        animation.Statistics.FilesRead.Should().Be(0, "a file that can't be read is not read again until it changes");
        string told = _builder.Told();
        told.IndexOf(file, StringComparison.Ordinal).Should().BeGreaterThan(-1).And.Be(told.LastIndexOf(file, StringComparison.Ordinal));
    }
}
