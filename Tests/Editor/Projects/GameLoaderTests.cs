using System;
using System.Reflection;

using Straylight.Editor.Projects;
using Straylight.Framework;

namespace Straylight.Editor.Tests.Projects;

public sealed class GameLoaderTests
{
    [Fact]
    public void MakesTheGameSetupOfTheAssembly()
    {
        Assembly assembly = typeof(GameLoaderTests).Assembly;

        using GameSetup setup = GameLoader.CreateSetup(assembly);

        setup.Should().BeOfType<TestGameSetup>();
    }

    [Fact]
    public void RefusesAnAssemblyWithNoGameSetup()
    {
        Assembly assembly = typeof(EditorProject).Assembly;

        Action create = () => GameLoader.CreateSetup(assembly);

        create.Should().Throw<InvalidOperationException>().WithMessage("*no GameSetup*");
    }
}
