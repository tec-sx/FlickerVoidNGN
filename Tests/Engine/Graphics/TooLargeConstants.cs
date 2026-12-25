using System.Runtime.InteropServices;

using Straylight.Engine.Graphics.Devices;

namespace Straylight.Engine.Graphics.Tests;

/// <summary>Push constants one word past the limit.</summary>
[StructLayout(LayoutKind.Sequential, Size = GraphicsLimits.PushConstantSize + 4)]
internal struct TooLargeConstants;
