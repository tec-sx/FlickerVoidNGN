using System;
using System.Text.Json;

namespace Straylight.Framework.Entities;

/// <summary>
/// What a table tells the Framework about itself, so that scenes and tools can handle a kind of component they know nothing else
/// about: its name in scene files, its place in the reading order, and how to read, write and remove its rows.
/// </summary>
public abstract class ComponentKind
{
    /// <summary>The key in scene files, such as "rigidBody".</summary>
    public readonly string Name;

    /// <summary>Kinds are read in this order, lowest first, so a body finds its transform already there.</summary>
    public readonly int Order;

    protected ComponentKind(string name, int order)
    {
        Name = name;
        Order = order;
    }

    /// <summary>A whole scene's rows of this kind at once: <paramref name="data"/>[i] is the row of <paramref name="entities"/>[i].</summary>
    public abstract void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data);

    /// <summary>One row as its scene file writes it, for the editor and for templates.</summary>
    public abstract void Write(Entity entity, Utf8JsonWriter writer);

    public abstract bool Has(Entity entity);

    public abstract void Remove(Entity entity);

    /// <summary>At the frame's end, the rows of every entity destroyed in it; entities without a row are skipped.</summary>
    public abstract void RemoveDestroyed(ReadOnlySpan<Entity> destroyed);

    /// <summary>Play began, or the entities were spawned while playing.</summary>
    public virtual void Activate(ReadOnlySpan<Entity> entities)
    {
    }

    public virtual void Deactivate(ReadOnlySpan<Entity> entities)
    {
    }
}
