using FlickerVoid.EngineLegacy.Animation.Clips;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>A key of a curve as its lane draws it: its time, value and how it runs to the next.</summary>
public readonly record struct CurvePoint(double Time, double Value, KeyShape Shape);
