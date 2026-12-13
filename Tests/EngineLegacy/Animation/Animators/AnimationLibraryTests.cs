using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Clips;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Animators;

public sealed class AnimationLibraryTests : IDisposable
{
    private readonly AnimationLibraryTestsBuilder _builder = new();

    [Fact]
    public void AChangedBlendSpaceOrSetupKeepsTheClipsReadAndAChangedClipForgetsThem()
    {
        using AnimationLibrary library = _builder.WithClip("Animations/Walk.fvclip").Build();
        Clip? read = library.FindClip("Animations/Walk.fvclip");

        _builder.Content.NotifyChanged("Animations/Move.fvblend");
        _builder.Content.NotifyChanged("Animations/Hero.fvanim");
        Clip? kept = library.FindClip("Animations/Walk.fvclip");
        int version = library.Version;
        _builder.Content.NotifyChanged("Animations/Walk.fvclip.bin");
        Clip? again = library.FindClip("Animations/Walk.fvclip");

        read.Should().NotBeNull();
        kept.Should().BeSameAs(read);
        version.Should().Be(2, "whoever plays a blend space or setup changed binds it again");
        again.Should().NotBeNull().And.NotBeSameAs(read);
    }

    public void Dispose() => _builder.Dispose();
}
