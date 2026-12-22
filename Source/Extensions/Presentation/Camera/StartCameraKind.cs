using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// The camera a scene starts on: <c>"startCamera": { "transition": { "type": "fade", "seconds": 0, "inSeconds": 1 } }</c> on an
/// entity with a <c>camera</c>, switched to as play begins or as the scene comes while playing (a cut unless a transition is
/// given). Not saved: the director's own section keeps the stack.
/// </summary>
internal sealed class StartCameraKind : ComponentKind
{
    public const string Key = "startCamera";

    private readonly CameraDirector? _director;
    private readonly EntityMap _map = new EntityMap(4);
    private CameraTransition[] _transitions;

    public StartCameraKind(CameraDirector? director)
        : base(Key, 60)
    {
        SetChoices("type", CameraTransition.TypeNames);
        SetDefaults("{ \"transition\": { \"type\": \"cut\", \"seconds\": 0.5 } }");
        _director = director;
        _transitions = new CameraTransition[_map.Capacity];
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its startCamera is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(row, this, context, i);
            string? problem;
            CameraTransition transition = CameraTransition.Read(fields, "transition"u8, out problem);
            if (problem is not null)
            {
                context.Problem(i, problem);
            }

            Entity entity = entities[i];
            Remove(entity);
            int at = _map.Add(entity);
            if (at == _transitions.Length)
            {
                Array.Resize(ref _transitions, _transitions.Length * 2);
            }

            _transitions[at] = transition;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        int row = _map.GetRow(entity);
        writer.WriteStartObject();
        if (row >= 0)
        {
            _transitions[row].Write(writer, "transition");
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_map.Remove(entity, out row, out moved))
        {
            return;
        }

        _transitions[row] = _transitions[moved];
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_map.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public override void Activate(ReadOnlySpan<Entity> entities)
    {
        if (_director is null)
        {
            return;
        }

        for (int i = 0; i < entities.Length; i++)
        {
            int row = _map.GetRow(entities[i]);
            if (row >= 0)
            {
                _director.Switch(entities[i], in _transitions[row]);
            }
        }
    }
}
