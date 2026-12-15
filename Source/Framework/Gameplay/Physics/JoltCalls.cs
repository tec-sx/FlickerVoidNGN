using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Gameplay.Physics;

/// <summary>
/// Calls into Jolt's C API that the binding has no method for, or makes in two calls: short reads that neither block nor call
/// back, so they skip the runtime's switch to native code.
/// </summary>
internal static unsafe partial class JoltCalls
{
    [LibraryImport("joltc")]
    [SuppressGCTransition]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    public static partial void JPH_BodyInterface_GetPositionAndRotation(nint bodies, uint id, Vector3* position, Quaternion* rotation);
}
