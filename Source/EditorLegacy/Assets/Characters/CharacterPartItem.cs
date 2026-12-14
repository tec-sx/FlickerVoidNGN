namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A part or a socket of the character in the explorer's Parts: its name and kind, or "socket".</summary>
public sealed record CharacterPartItem(string Name, string Detail, bool IsSocket);
