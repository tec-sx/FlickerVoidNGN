using System;
using System.Numerics;

using Straylight.Editor.Core.Characters;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Editor.Core.Tests.Characters;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class CharacterStageTests : IDisposable
{
    private readonly CharacterStageTestsBuilder _builder = new CharacterStageTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ShowsTheCharacterAloneWithTheWorkLightAndNothingOfTheLevel()
    {
        _builder.Build();

        _builder.Scene.Game.Names.Count.Should().Be(2, "the character and the work light; the level's lamp and day are left out");
        _builder.Lights.Count.Should().Be(1);
    }

    [Fact]
    public void TheWorkLightIsAPlainPointLightAtTheViewReachingPastItsPivot()
    {
        _builder.Build();

        PointLight light = _builder.OnlyLight();

        light.Color.Should().Be(Vector3.One);
        light.Intensity.Should().Be(1);
        light.CastsShadows.Should().BeFalse();
        light.Range.Should().BeApproximately((3 * 2) + 5, 1e-4f);
    }

    [Fact]
    public void TheWorkLightReachesFartherAsTheViewMovesAway()
    {
        CharacterStage stage = _builder.Build();
        _builder.Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 6);

        stage.Update();

        _builder.OnlyLight().Range.Should().BeApproximately((6 * 2) + 5, 1e-4f);
    }
}
