using System;
using System.Text.Json;

namespace Straylight.Framework.Scenes;

/// <summary>One kind's rows in a build: the places of the entities that carry it and their data, in place order.</summary>
internal sealed class BuildKind
{
    public readonly string Name;
    public int[] Places = new int[16];
    public JsonElement[] Data = new JsonElement[16];
    public int Count;

    public BuildKind(string name)
    {
        Name = name;
    }

    public void Add(int place, JsonElement data)
    {
        if (Count == Places.Length)
        {
            Array.Resize(ref Places, Count * 2);
            Array.Resize(ref Data, Count * 2);
        }

        Places[Count] = place;
        Data[Count] = data;
        Count++;
    }
}
