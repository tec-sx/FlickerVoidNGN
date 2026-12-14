namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A line of the character's explorer: a folder of animations, or a clip or blend space in it, indented by its depth.</summary>
public sealed record CharacterExplorerItem(string Name, string Path, bool IsFolder, int Depth, string Icon, string Detail);
