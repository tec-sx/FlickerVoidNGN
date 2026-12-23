using System.Collections;

namespace Straylight.Editor.Core.Inspector;

/// <summary>Adds to and takes from a property's list of objects, which stay the same objects: in place where the list grows, as a new array where it is one.</summary>
public static class EditableList
{
    public static void Add(ObjectProperty property, object item)
    {
        IList list = (IList)property.Get()!;
        if (!list.IsFixedSize)
        {
            list.Add(item);
            property.Set(list);
            return;
        }

        Array grown = MakeArray(property, list.Count + 1);
        list.CopyTo(grown, 0);
        grown.SetValue(item, list.Count);
        property.Set(grown);
    }

    public static void RemoveAt(ObjectProperty property, int index)
    {
        IList list = (IList)property.Get()!;
        if (!list.IsFixedSize)
        {
            list.RemoveAt(index);
            property.Set(list);
            return;
        }

        Array left = MakeArray(property, list.Count - 1);
        for (int i = 0; i < left.Length; i++)
        {
            int from = i;
            if (i >= index)
            {
                from = i + 1;
            }

            left.SetValue(list[from], i);
        }

        property.Set(left);
    }

    private static Array MakeArray(ObjectProperty property, int length)
    {
        Type element = property.Type.GetElementType()!;
        return Array.CreateInstance(element, length);
    }
}
