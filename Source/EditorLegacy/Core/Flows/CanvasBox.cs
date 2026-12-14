namespace FlickerVoid.EditorLegacy.Core.Flows;

/// <summary>Where a node stands on the canvas, and whether it is selected.</summary>
public readonly record struct CanvasBox(double X, double Y, double Width, double Height, bool IsSelected);
