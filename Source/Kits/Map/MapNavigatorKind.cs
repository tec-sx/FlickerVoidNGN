using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Kits.Map;

/// <summary>The scene kind <c>"mapNavigator": { }</c>: the one whose place the maps and the compass are read from, the protagonist. The last one read wins.</summary>
public sealed class MapNavigatorKind : ComponentKind
{
    public const string Key = "mapNavigator";

    private readonly Maps _maps;

    public MapNavigatorKind(Maps maps)
        : base(Key, 81)
    {
        _maps = maps;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            if (data[i].ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its mapNavigator is not an object.");
                continue;
            }

            _maps.Navigator = entities[i];
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _maps.Navigator == entity && !entity.IsNone;
    }

    public override void Remove(Entity entity)
    {
        if (_maps.Navigator == entity)
        {
            _maps.Navigator = Entity.None;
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
