using FlickerVoid.EditorLegacy.Core.Tests.Scenes;
using FlickerVoid.EditorLegacy.Persistence.Projects;
using FlickerVoid.EditorLegacy.Projects;

namespace FlickerVoid.EditorLegacy.Tests.Projects;

/// <summary>Builds a game compiler over an edited scene, with a project builder that "builds" this test assembly as the game.</summary>
internal sealed class GameCompilerTestsBuilder : IDisposable
{
    public const string GameProject = "/game/Game.csproj";

    public GameCompilerTestsBuilder()
    {
        string program = typeof(GameCompilerTestsBuilder).Assembly.Location;
        Builder.Build(GameProject, null).Returns(program);
    }

    public EditorSceneTestsBuilder Scenes { get; } = new();

    public IProjectBuilder Builder { get; } = Substitute.For<IProjectBuilder>();

    public GameCompiler Build() => new(Scenes.Scene, GameProject, Builder, null);

    public void Dispose() => Scenes.Dispose();
}
