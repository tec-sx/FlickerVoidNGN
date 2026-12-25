using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Behaviour;

/// <summary>
/// The kinds of task there are, by the name tree files give in <c>"type"</c>. The root declares its own; parts and kits declare
/// theirs. Looked up while loading, never in a frame. Pattern: Registry.
/// </summary>
public sealed class BehaviourTaskTypes
{
    private readonly Dictionary<string, Func<FieldReader, BehaviourTask>> _readers = new Dictionary<string, Func<FieldReader, BehaviourTask>>(StringComparer.Ordinal);

    public void Register<T>(string name, JsonTypeInfo<T> json) where T : BehaviourTask
    {
        JsonReader<T> reader = new JsonReader<T>(json);
        Register(name, reader.Read);
    }

    public void Register(string name, Func<FieldReader, BehaviourTask> read)
    {
        if (!_readers.TryAdd(name, read))
        {
            throw new InvalidOperationException("The task '" + name + "' was declared twice.");
        }
    }

    /// <summary>A task as files write it; a kind nobody declared throws, naming it.</summary>
    public BehaviourTask Read(string type, FieldReader fields)
    {
        Func<FieldReader, BehaviourTask>? read;
        if (!_readers.TryGetValue(type, out read))
        {
            throw new JsonException("No task is named '" + type + "'.");
        }

        return read(fields);
    }
}
