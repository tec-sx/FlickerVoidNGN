using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Framework;

/// <summary>The scene kind <c>"player": { }</c>: whom the player plays (<see cref="Game.Player"/>). The last one read wins.</summary>
public sealed class PlayerKind : ComponentKind
{
    public const string Key = "player";

    private readonly Game _game;

    public PlayerKind(Game game)
        : base(Key, 5)
    {
        BelongsToWorld = true;
        _game = game;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            _game.Player = entities[i];
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _game.Player == entity && !entity.IsNone;
    }

    public override void Remove(Entity entity)
    {
        if (_game.Player == entity)
        {
            _game.Player = Entity.None;
        }
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }
}
