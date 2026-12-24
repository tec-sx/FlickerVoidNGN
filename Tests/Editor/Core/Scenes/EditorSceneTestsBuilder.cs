using System;
using System.IO;

using Straylight.Editor.Core.Projects;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Persistence.Projects;
using Straylight.Editor.Tests;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Services.Logging;

namespace Straylight.Editor.Core.Tests.Scenes;

/// <summary>
/// The edited scene of a project in a temporary folder, shown by the test game; scenes are written into the project's content.
/// Skips the test on a machine with no GPU, as the scene's game draws.
/// </summary>
internal sealed class EditorSceneTestsBuilder : IDisposable
{
    public const string ProjectName = "Hollow";

    private readonly string _folder;
    private EditorScene? _scene;
    private GameCode? _code;

    public EditorSceneTestsBuilder()
    {
        string folderName = Path.GetRandomFileName();
        _folder = Path.Combine(Path.GetTempPath(), folderName);
        string content = Path.Combine(_folder, "Content");
        Directory.CreateDirectory(content);
    }

    public string ContentFolder
    {
        get { return Path.Combine(_folder, "Content"); }
    }

    public EditorScene Scene
    {
        get
        {
            if (_scene is null)
            {
                _scene = Build();
            }

            return _scene;
        }
    }

    /// <summary>Shows it by another game than the tests' own.</summary>
    public EditorSceneTestsBuilder WithGame(GameCode code)
    {
        _code = code;
        return this;
    }

    /// <summary>Writes a scene file into the project's content.</summary>
    public EditorSceneTestsBuilder WithScene(string path, string json)
    {
        string fullPath = Path.Combine(ContentFolder, path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(fullPath, json);
        return this;
    }

    /// <summary>Writes a scene of the given entries, each an entity's JSON object, and opens it.</summary>
    public EditorScene Open(string path, string entities)
    {
        WithScene(path, "{ \"entities\": [ " + entities + " ] }");
        EditorScene scene = Scene;
        scene.Open(path);
        return scene;
    }

    public string ReadScene(string path)
    {
        string fullPath = Path.Combine(ContentFolder, path);
        return File.ReadAllText(fullPath);
    }

    public void Dispose()
    {
        if (_scene is not null)
        {
            _scene.Dispose();
        }

        Directory.Delete(_folder, true);
    }

    private EditorScene Build()
    {
        string file = Path.Combine(_folder, ProjectName + EditorProject.Extension);
        File.WriteAllText(file, "{ \"game\": \"Source/Hollow.csproj\" }");
        IProjectBuilder builder = Substitute.For<IProjectBuilder>();
        string program = typeof(TestGameSetup).Assembly.Location;
        builder.Build(Arg.Any<string>(), Arg.Any<IProgress<BuildProgress>?>()).Returns(program);
        EditorProject project = EditorProject.Open(file, builder, null);
        string built = Path.Combine(AppContext.BaseDirectory, "Content");
        GameCode code = _code is null ? GameCode.FromType(typeof(TestGameSetup), built) : _code;
        ILogOutput[] log = Array.Empty<ILogOutput>();
        try
        {
            return new EditorScene(project, code, log);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }
    }
}
