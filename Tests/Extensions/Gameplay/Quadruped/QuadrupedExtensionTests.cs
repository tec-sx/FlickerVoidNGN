using System;
using Straylight.Extensions.Gameplay.Biped.Tests;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework;

namespace Straylight.Extensions.Gameplay.Quadruped.Tests;

public sealed class QuadrupedExtensionTests : IDisposable
{
    private readonly CharacterKindTestsBuilder _builder = new CharacterKindTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsAfterTheCharacterExtension()
    {
        QuadrupedExtension quadruped = new QuadrupedExtension();

        Game game = _builder.WithKind(quadruped).Build();

        game.Modules.Get<QuadrupedExtension>().Should().BeSameAs(quadruped);
        quadruped.Name.Should().Be("Quadruped");
    }

    [Fact]
    public void IsRefusedWithoutTheCharacterExtension()
    {
        _builder.WithModules(new QuadrupedExtension());

        Action build = () => _builder.Build();

        build.Should().Throw<InvalidOperationException>().WithMessage("The Quadruped extension builds on the Character extension: list Character before Quadruped.");
    }

    [Fact]
    public void NamesItsContentWhereTheContentBuildPutsIt()
    {
        QuadrupedExtension.Dog.Should().Be("Extensions/Quadruped/Dog.slcharacter");
        QuadrupedExtension.Skeleton.Should().Be("Extensions/Quadruped/Quadruped.slskeleton");
    }
}
