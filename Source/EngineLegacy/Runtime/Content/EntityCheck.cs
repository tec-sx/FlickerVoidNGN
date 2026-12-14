using System.Text.Json;

namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>
/// A module's rule for a scene's or template's entity, given its components by name as written (with its template's), which adds a
/// sentence to <paramref name="problems"/> for each mistake, such as a component that needs another one on the same entity.
/// </summary>
public delegate void EntityCheck(IReadOnlyDictionary<string, JsonElement> components, ICollection<string> problems);
