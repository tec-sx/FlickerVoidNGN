namespace FlickerVoid.Engine.Ui.Tests.Drawing;

/// <summary>The largest difference of a channel between two frames, how many pixels differ by more than UiCanvasTestsBuilder.VisibleDifference levels, and the actual frame's total brightness over the expected's.</summary>
internal readonly record struct FrameDifference(int Largest, int Differing, double Weight);
