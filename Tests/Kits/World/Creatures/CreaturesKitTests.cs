using Straylight.Extensions.Character;
using Straylight.Framework;

namespace Straylight.Kits.Creatures.Tests;

public sealed class CreaturesKitTests : IDisposable
{
    private readonly CreatureTestsBuilder _builder = new CreatureTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsAfterTheCharacterExtension()
    {
        Game game = _builder.WithKit().Build();

        game.Modules.Get<CreaturesKit>().Name.Should().Be("Creatures");
    }

    [Fact]
    public void IsRefusedWhenTheCharacterExtensionComesAfterIt()
    {
        _builder.WithModules(new CreaturesKit(), new CharacterExtension());

        Action build = () => _builder.Build();

        build.Should().Throw<InvalidOperationException>().WithMessage("Creatures builds on the Character extension: list Character before Creatures.");
    }

    [Theory]
    [InlineData(CreaturesKit.HumanoidSkeleton)]
    [InlineData(CreaturesKit.MixamoSkeleton)]
    [InlineData(CreaturesKit.Person)]
    [InlineData(CreaturesKit.QuadrupedSkeleton)]
    [InlineData(CreaturesKit.Dog)]
    [InlineData(CreaturesKit.VolantSkeleton)]
    [InlineData(CreaturesKit.Bird)]
    public void NamesItsContentWhereTheContentBuildPutsIt(string file)
    {
        File.Exists(Path.Combine(AppContext.BaseDirectory, "Content", file)).Should().BeTrue();
    }
}
