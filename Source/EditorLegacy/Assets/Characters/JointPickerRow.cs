namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A joint in the joint picker: its name, and its parent's name or, for a joint already in what opened the picker, that mark.</summary>
public sealed record JointPickerRow(string Name, string Note, bool IsMarked);
