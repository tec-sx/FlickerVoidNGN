using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>The push constants of Shaders/UiCanvas.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct UiCanvasConstants(Vector2 Scale, Vector2 Translate, uint Quads, uint Placements, uint ClampSampler, uint WrapSampler);
