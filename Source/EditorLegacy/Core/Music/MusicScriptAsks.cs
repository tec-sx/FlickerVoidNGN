namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A script (flow) of the project and the tags its nodes ask the music for.</summary>
public sealed record MusicScriptAsks(string Name, IReadOnlyList<string> Asks);
