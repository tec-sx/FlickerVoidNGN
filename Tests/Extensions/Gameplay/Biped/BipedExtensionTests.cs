using System;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework;

namespace Straylight.Extensions.Gameplay.Biped.Tests;

public sealed class BipedExtensionTests : IDisposable
{
    private readonly CharacterKindTestsBuilder _builder = new CharacterKindTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsAfterTheCharacterExtension()
    {
        BipedExtension biped = new BipedExtension();

        Game game = _builder.WithKind(biped).Build();

        game.Modules.Get<BipedExtension>().Should().BeSameAs(biped);
        biped.Name.Should().Be("Biped");
    }

    [Fact]
    public void IsRefusedWhenTheCharacterExtensionComesAfterIt()
    {
        _builder.WithModules(new BipedExtension(), new CharacterExtension());

        Action build = () => _builder.Build();

        build.Should().Throw<InvalidOperationException>().WithMessage("The Biped extension builds on the Character extension: list Character before Biped.");
    }

    [Fact]
    public void NamesItsContentWhereTheContentBuildPutsIt()
    {
        BipedExtension.Person.Should().Be("Extensions/Biped/Person.slcharacter");
        BipedExtension.Skeleton.Should().Be("Extensions/Biped/Humanoid.slskeleton");
        BipedExtension.Mixamo.Should().Be("Extensions/Biped/Mixamo.slskeleton");
    }
}
