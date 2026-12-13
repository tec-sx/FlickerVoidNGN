using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Events;

namespace FlickerVoid.EngineLegacy.Interaction.Highlights;

/// <summary>
/// Highlights an interactable with a <see cref="FocusHighlight"/> while any interactor has it in focus, and takes the highlight off
/// when the last one looks away: an outline request on it and its nested entities, or their meshes drawn with the highlight's material.
/// </summary>
public sealed class FocusHighlightSystem
{
    /// <summary>The source of the outline requests a focus makes.</summary>
    public static readonly Tag Source = new("Outline.Focus");

    /// <summary>A material highlight fills this many parts at least, as a model's part count is the renderer's to know.</summary>
    private const int MaterialSlots = 16;

    private readonly World _world;
    private readonly InteractionSettings _settings;
    private readonly Dictionary<Entity, HighlightedMeshes> _replaced = [];
    private readonly Dictionary<Entity, int> _focusers = [];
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
            Leave(changed.Previous);
        }

        if (changed.Target != Entity.Null)
        {
            Enter(changed.Target);
        }
    }

    /// <summary>Counts an interactor in on the target, highlighting it for the first.</summary>
    private void Enter(Entity target)
    {
        _focusers.TryGetValue(target, out int count);
        _focusers[target] = count + 1;
        if (count == 0)
        {
            Apply(target);
        }
    }

    /// <summary>Counts an interactor out of the target, taking the highlight off with the last.</summary>
    private void Leave(Entity target)
    {
        if (!_focusers.TryGetValue(target, out int count))
        {
            return;
        }

        if (count > 1)
        {
            _focusers[target] = count - 1;
            return;
        }

        _focusers.Remove(target);
        Restore(target);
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
        TransformHierarchy.CollectDescendants(_world, target, _parts);
        _parts.Add(target);
    }
}
