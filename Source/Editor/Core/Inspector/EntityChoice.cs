namespace Straylight.Editor.Core.Inspector;

/// <summary>An entity an entity field may name: its id, its name and where it sits (the entities it is nested under).</summary>
public sealed class EntityChoice
{
    public EntityChoice(string id, string name, string place)
    {
        Id = id;
        Name = name;
        Place = place;
    }

    public string Id { get; }

    public string Name { get; }

    /// <summary>The names of the entities it is nested under, outermost first (Building 1 / Door), or empty at the top.</summary>
    public string Place { get; }
}
