using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor.Assets.Clips;

/// <summary>A key of a curve as its lane draws it: its time, value and how it runs to the next.</summary>
public readonly record struct CurvePoint(double Time, double Value, KeyShape Shape);
