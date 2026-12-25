using System;
using System.Text.Json;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The kind <c>"walker": { "radius": 2, "gather": "&lt;id&gt;" }</c>. Its rows live in the kit's table; as play begins each
/// walker but the player runs the keeper's tree, its target the one it gathers at.
/// </summary>
public sealed class WalkerKind : ComponentKind
{
    private readonly CourtyardGame _yard;

    public WalkerKind(CourtyardGame yard)
        : base("walker", 50)
    {
        BelongsToWorld = true;
        _yard = yard;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            ref Walker walker = ref _yard.Walkers.Add(entities[i]);
            walker.Radius = ReadNumber(row, "radius", 1);
            JsonElement gather;
            if (row.TryGetProperty("gather", out gather))
            {
                string text = gather.GetString() ?? string.Empty;
                EntityId id;
                if (EntityId.TryParse(text, out id))
                {
                    walker.Gather = context.Resolve(i, id);
                }
                else
                {
                    context.Problem(i, "its gather is not an id");
                }
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        Walker walker = _yard.Walkers.Get(entity);
        EntityId gather = _yard.Game.Names.GetId(walker.Gather);
        writer.WriteStartObject();
        writer.WriteNumber("radius", walker.Radius);
        writer.WriteString("gather", gather.ToString());
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _yard.Walkers.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _yard.Walkers.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            _yard.Walkers.Remove(destroyed[i]);
        }
    }

    public override void Activate(ReadOnlySpan<Entity> entities)
    {
        BehaviourManager behaviour = _yard.Game.Behaviour;
        TransformManager transforms = _yard.Game.Transforms;
        for (int i = 0; i < entities.Length; i++)
        {
            ref Walker walker = ref _yard.Walkers.Get(entities[i]);
            walker.Home = transforms.GetWorldPosition(entities[i]);

            // Who is the player goes where the player's hand sends them, and nowhere of their own.
            if (entities[i] == _yard.Game.Player)
            {
                continue;
            }

            behaviour.Add(entities[i], _yard.Tree);
            behaviour.SetValue(entities[i], _yard.GatherKey, BehaviourValue.From(walker.Gather));
        }
    }

    public override void Deactivate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            _yard.Game.Behaviour.Remove(entities[i]);
        }
    }

    private static float ReadNumber(JsonElement row, string name, float fallback)
    {
        JsonElement value;
        if (row.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return fallback;
    }
}
