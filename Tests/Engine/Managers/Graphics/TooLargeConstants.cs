using System.Runtime.InteropServices;

using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Tests;

/// <summary>Push constants one word past the limit.</summary>
[StructLayout(LayoutKind.Sequential, Size = GraphicsLimits.PushConstantSize + 4)]
internal struct TooLargeConstants;
