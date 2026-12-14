namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A level of detail in the Levels card: how many joints it poses, the most weights a vertex has and the screen share it switches below.</summary>
public sealed record CharacterLodRow(int Level, string Name, int Joints, int Weights, string Screen);
