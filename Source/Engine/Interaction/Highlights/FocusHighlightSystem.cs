using Arch.Core;

using FlickerVoid.Engine.Gameplay.Tags;
using FlickerVoid.Engine.Interaction.Interactors;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Rendering.Outlines;
using FlickerVoid.Engine.Runtime.Components;
using FlickerVoid.Engine.Runtime.Entities;
using FlickerVoid.Engine.Runtime.Events;

namespace FlickerVoid.Engine.Interaction.Highlights;

/// <summary>
/// Highlights an interactable with a <see cref="FocusHighlight"/> while an interactor has it in focus, and takes the highlight off
/// when the focus moves: an outline request on it and its nested entities, or their meshes drawn with the highlight's material.
/// </summary>
public sealed class FocusHighlightSystem
{
    /// <summary>The source of the outline requests a focus makes.</summary>
    public static readonly Tag Source = new("Outline.Focus");

    /// <summary>A material highlight fills this many parts at least, as a model's part count is the renderer's to know.</summary>
    private const int MaterialSlots = 16;

    private static readonly QueryDescription Nested = new QueryDescription().WithAny<EntityParent, NestedUnder>();

    private readonly World _world;
    private readonly InteractionSettings _settings;
    private readonly Dictionary<Entity, HighlightedMeshes> _replaced = [];
    private readonly List<Entity> _parts = [];

    public FocusHighlightSystem(World world, EventBus events, InteractionSettings settings)
    {
        _world = world;
        _settings = settings;
        events.Handle((in FocusChangedEvent changed) => Handle(changed));
    }

    private void Handle(in FocusChangedEvent changed)
    {
        if (changed.Previous != Entity.Null)
        {
            Restore(changed.Previous);
        }

        if (changed.Target != Entity.Null)
        {
            Apply(changed.Target);
        }
    }

    private void Apply(Entity target)
    {
        if (!_world.IsAlive(target) || !_world.TryGet(target, out FocusHighlight highlight))
        {
            return;
        }

        HighlightSetup setup = highlight.Setup ?? _settings.Highlight;
        CollectParts(target);
        if (setup.Type == HighlightType.Outline)
        {
            foreach (Entity part in _parts)
            {
                OutlineRequests.Request(_world, part, Source, setup.Color, setup.Priority);
            }

            return;
        }

        List<(Entity Entity, string[]? Materials)> replaced = [];
        foreach (Entity part in _parts)
        {
            if (!_world.TryGet(part, out MeshRenderer renderer))
            {
                continue;
            }

            replaced.Add((part, renderer.Materials));
            int count = Math.Max(renderer.Materials?.Length ?? 0, MaterialSlots);
            renderer.Materials = Enumerable.Repeat(setup.Material, count).ToArray();
            _world.Set(part, renderer);
        }

        _replaced[target] = new HighlightedMeshes(replaced);
    }

    private void Restore(Entity target)
    {
        if (_replaced.Remove(target, out HighlightedMeshes? meshes))
        {
            foreach ((Entity part, string[]? materials) in meshes.Replaced)
            {
                if (_world.IsAlive(part) && _world.TryGet(part, out MeshRenderer renderer))
                {
                    renderer.Materials = materials;
                    _world.Set(part, renderer);
                }
            }
        }

        if (!_world.IsAlive(target))
        {
            return;
        }

        CollectParts(target);
        foreach (Entity part in _parts)
        {
            OutlineRequests.Withdraw(_world, part, Source);
        }
    }

    /// <summary>The target and every entity nested under it, at any depth.</summary>
    private void CollectParts(Entity target)
    {
        _parts.Clear();
        _parts.Add(target);
        _world.Query(in Nested, (Entity entity) =>
        {
            if (IsUnder(entity, target))
            {
                _parts.Add(entity);
            }
        });
    }

    private bool IsUnder(Entity entity, Entity target)
    {
        Entity current = entity;
        for (int depth = 0; depth < 32; depth++)
        {
            if (!TransformHierarchy.TryGetParent(_world, current, out Entity parent))
            {
                return false;
            }

            if (parent == target)
            {
                return true;
            }

            current = parent;
        }

        return false;
    }
}
