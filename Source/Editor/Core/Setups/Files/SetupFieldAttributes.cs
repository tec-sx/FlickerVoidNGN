using System;
using System.Reflection;

namespace Straylight.Editor.Core.Setups.Files;

/// <summary>A field's own attributes and one the editor gives it, such as the content files it names.</summary>
public sealed class SetupFieldAttributes : ICustomAttributeProvider
{
    private readonly FieldInfo _field;
    private readonly Attribute _added;

    public SetupFieldAttributes(FieldInfo field, Attribute added)
    {
        _field = field;
        _added = added;
    }

    public object[] GetCustomAttributes(bool inherit)
    {
        object[] own = _field.GetCustomAttributes(inherit);
        object[] all = new object[own.Length + 1];
        Array.Copy(own, all, own.Length);
        all[own.Length] = _added;
        return all;
    }

    public object[] GetCustomAttributes(Type attributeType, bool inherit)
    {
        if (attributeType.IsInstanceOfType(_added))
        {
            Array found = Array.CreateInstance(attributeType, 1);
            found.SetValue(_added, 0);
            return (object[])found;
        }

        return _field.GetCustomAttributes(attributeType, inherit);
    }

    public bool IsDefined(Type attributeType, bool inherit)
    {
        return attributeType.IsInstanceOfType(_added) || _field.IsDefined(attributeType, inherit);
    }
}
