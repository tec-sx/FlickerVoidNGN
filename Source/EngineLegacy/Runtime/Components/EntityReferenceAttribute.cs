namespace FlickerVoid.EngineLegacy.Runtime.Components;

/// <summary>Marks a string property, or a list of strings, as the name or names of entities of the same scene, so renaming one in the editor rewrites it and content checks find it.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class EntityReferenceAttribute : Attribute;
