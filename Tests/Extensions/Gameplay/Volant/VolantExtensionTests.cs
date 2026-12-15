using System;
using Straylight.Extensions.Gameplay.Biped.Tests;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework;

namespace Straylight.Extensions.Gameplay.Volant.Tests;

public sealed class VolantExtensionTests : IDisposable
{
    private readonly CharacterKindTestsBuilder _builder = new CharacterKindTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsAfterTheCharacterExtension()
    {
        VolantExtension volant = new VolantExtension();

        Game game = _builder.WithKind(volant).Build();

        game.Modules.Get<VolantExtension>().Should().BeSameAs(volant);
        volant.Name.Should().Be("Volant");
    }

    [Fact]
    public void IsRefusedWithoutTheCharacterExtension()
    {
        _builder.WithModules(new VolantExtension());

        Action build = () => _builder.Build();

        build.Should().Throw<InvalidOperationException>().WithMessage("The Volant extension builds on the Character extension: list Character before Volant.");
    }

    [Fact]
    public void NamesItsContentWhereTheContentBuildPutsIt()
    {
        VolantExtension.Bird.Should().Be("Extensions/Volant/Bird.slcharacter");
        VolantExtension.Skeleton.Should().Be("Extensions/Volant/Volant.slskeleton");
    }
}
