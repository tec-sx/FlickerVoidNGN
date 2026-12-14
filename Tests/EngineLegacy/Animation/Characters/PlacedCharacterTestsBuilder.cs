using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Creations;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Characters;

/// <summary>Builds a game with animation over a temporary content folder of character files, deleted when disposed.</summary>
internal sealed class PlacedCharacterTestsBuilder : IDisposable
{
    private readonly Game _game = new(NullLoggerFactory.Instance);
    private readonly string _contentFolder;
    private readonly ContentManager _content;

    public PlacedCharacterTestsBuilder()
    {
        string folderName = Path.GetRandomFileName();
        _contentFolder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(_contentFolder);
        _game.AddAnimation();
        _content = new ContentManager(_contentFolder);
        _game.Services.AddService<IContentManager>(_content);
    }

    public World World => _game.World;

    public void WithFile(string path, string json)
    {
        string fullPath = Path.Combine(_contentFolder, path);
        File.WriteAllText(fullPath, json);
    }

    /// <summary>An entity of the character file, started as a scene's are.</summary>
    public Entity Place(string file)
    {
        PlacedCharacter character = new() { File = file };
        Entity entity = _game.World.Create(new Transform(), character);
        _game.Lifecycle.Start(_game.World, entity);
        return entity;
    }

    /// <summary>The placed character's body part, or <see cref="Entity.Null"/> when it has none.</summary>
    public Entity Body(Entity placed)
    {
        CreationParts parts = _game.Services.GetService<CreationParts>()!;
        return parts.Find(placed, "body");
    }

    /// <summary>Reports the file changed on disk, as the content watcher would.</summary>
    public void NotifyChanged(string path)
    {
        _content.NotifyChanged(path);
    }

    public void Stop(Entity entity)
    {
        _game.Lifecycle.Stop(_game.World, entity);
    }

    public void Dispose()
    {
        _game.Dispose();
        Directory.Delete(_contentFolder, recursive: true);
    }
}
