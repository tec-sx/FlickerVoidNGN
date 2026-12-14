namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>A file or tag a file names, and where in it (<c>Innkeeper › dialogue</c>, <c>line 12</c>).</summary>
public readonly record struct ContentName(string Value, string Where);
