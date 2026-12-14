using System.Text.Json;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Creations;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>
/// Spawns the body of each placed character as its entity attaches, in the editor and the game: a part drawing the mesh its file
/// (or what it extends) names, playing the mesh's own takes, through the file's setup and its procedural set-up when it names
/// one; and brings it in line when a character file changes. A frame system for its lifetime.
/// </summary>
internal sealed class PlacedCharacters : BaseSystem<World, GameTime>
{
    /// <summary>The id of the body's part.</summary>
    public const string BodyPart = "body";

    private static readonly QueryDescription Placed = new QueryDescription().WithAll<PlacedCharacter>();

    private readonly CreationParts _parts;
    private readonly Func<IContentManager?> _content;
    private readonly ILogger _logger;
    private readonly List<(Entity Root, string File)> _placed = [];
    private IContentManager? _watched;

    public PlacedCharacters(World world, CreationParts parts, Func<IContentManager?> content, ILogger logger)
        : base(world)
    {
        _parts = parts;
        _content = content;
        _logger = logger;
        _parts.AddKind<PlacedCharacter>(character => Describe(character.File));
    }

    public override void Dispose()
    {
        if (_watched is not null)
        {
            _watched.Changed -= HandleChanged;
        }

        base.Dispose();
    }

    private IReadOnlyList<PartData> Describe(string path)
    {
        if (_content() is not { } content)
        {
            return [];
        }

        Watch(content);
        string body;
        string setup;
        try
        {
            CharacterFiles files = new(content);
            CharacterFile file = files.Read(path);
            body = file.FindBody();
            setup = file.Setup;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or JsonException)
        {
            _logger.LogWarning("Can't read character {File}: {Message}", path, exception.Message);
            return [];
        }

        if (body.Length == 0)
        {
            return [];
        }

        MeshRenderer renderer = new() { Mesh = body };
        PartData drawn = new PartData(BodyPart, new Transform()).With(renderer);
        if (setup.Length == 0)
        {
            PartData taking = drawn.With(new MeshAnimator());
            return [taking];
        }

        Animator animator = new() { Character = path, Plays = { [Animator.FullBody] = body } };
        PartData animated = drawn.With(animator);
        return [animated];
    }

    private void Watch(IContentManager content)
    {
        if (_watched == content)
        {
            return;
        }

        if (_watched is not null)
        {
            _watched.Changed -= HandleChanged;
        }

        _watched = content;
        content.Changed += HandleChanged;
    }

    /// <summary>Any character file may be extended by placed ones, so each placed character is described again.</summary>
    private void HandleChanged(string fullPath)
    {
        if (!fullPath.EndsWith(CharacterFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _placed.Clear();
        World.Query(in Placed, (Entity entity, ref PlacedCharacter character) => _placed.Add((entity, character.File)));
        foreach ((Entity root, string file) in _placed)
        {
            IReadOnlyList<PartData> parts = Describe(file);
            _parts.Patch(root, parts);
        }
    }
}
