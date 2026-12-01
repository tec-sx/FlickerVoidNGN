namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>What a canvas did in a frame: quads and placements written to the GPU, and whether it drew its texture again.</summary>
public readonly record struct UiCanvasCounts(int QuadsWritten, int PlacementsWritten, bool Redrawn);
