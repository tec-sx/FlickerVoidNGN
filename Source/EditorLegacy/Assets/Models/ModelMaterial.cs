namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>A material of a model: its name and the size of its base colour picture, 0 by 0 without one.</summary>
public sealed record ModelMaterial(string Name, int TextureWidth, int TextureHeight);
