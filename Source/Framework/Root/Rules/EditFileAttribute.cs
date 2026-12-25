using System;

namespace Straylight.Framework.Rules;

/// <summary>A text of a definition that names a content file of the extensions given, picked from the content in the editor.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class EditFileAttribute : Attribute
{
    public EditFileAttribute(params string[] extensions)
    {
        Extensions = extensions;
    }

    public string[] Extensions { get; }
}
