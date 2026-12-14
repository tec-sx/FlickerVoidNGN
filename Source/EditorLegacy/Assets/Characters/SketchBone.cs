using System.Numerics;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A bone of the New character preview's drawing: from joint to joint on the preview, from 0 to 1 across and down, and its flesh's radius in the preview's heights.</summary>
public readonly record struct SketchBone(Vector2 From, Vector2 To, float Radius);
