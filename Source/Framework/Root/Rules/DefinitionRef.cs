namespace Straylight.Framework.Rules;

/// <summary>
/// A field naming a definition of a kind by its id (<c>"needs": "Item.Ale"</c>): the reference to a data asset. The library finds
/// it once every file of a load was read, so files may name one another in any order; <see cref="Value"/> is null until then, for
/// an empty reference, or when no definition of the kind has the id (a problem of the load).
/// </summary>
public sealed class DefinitionRef<T> : DefinitionReference where T : Definition
{
    private T? _value;

    public DefinitionRef()
    {
    }

    public DefinitionRef(Tag id)
    {
        Id = id;
    }

    public T? Value
    {
        get
        {
            return _value;
        }
    }

    public bool IsNone
    {
        get
        {
            return Id.IsNone;
        }
    }

    internal override bool Resolve(DefinitionLibrary library)
    {
        if (Id.IsNone)
        {
            _value = null;
            return true;
        }

        return library.TryGet(Id, out _value);
    }
}
