using System;

namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>
/// A Vulkan call failed. It carries the result, so a lost device, memory that ran out and a wrong argument can be told apart; it is
/// an <see cref="InvalidOperationException"/>, as every such failure was before.
/// </summary>
public sealed class GraphicsException : InvalidOperationException
{
    /// <summary>Vulkan's result as its number, such as -4 for a lost device.</summary>
    public readonly int Code;

    /// <summary>The result's name as the Vulkan specification writes it, such as <c>VK_ERROR_DEVICE_LOST</c>.</summary>
    public readonly string ResultName;

    /// <summary>The device is gone (a driver update, a GPU reset, or a GPU that stopped answering): nothing more can be drawn with it.</summary>
    public readonly bool IsDeviceLost;

    /// <summary>The machine's or the GPU's memory ran out.</summary>
    public readonly bool IsOutOfMemory;

    internal GraphicsException(int code, string resultName, bool deviceLost, bool outOfMemory, string message)
        : base(message)
    {
        Code = code;
        ResultName = resultName;
        IsDeviceLost = deviceLost;
        IsOutOfMemory = outOfMemory;
    }
}
