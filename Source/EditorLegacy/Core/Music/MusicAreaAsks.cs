namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A music area of the open scene and the tags it asks for while the listener is inside it.</summary>
public sealed record MusicAreaAsks(string Name, string Scene, IReadOnlyList<string> Asks);
