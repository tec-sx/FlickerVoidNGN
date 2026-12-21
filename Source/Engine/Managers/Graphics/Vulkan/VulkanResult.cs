using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;

using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Vulkan;

/// <summary>Turns failed Vulkan results into exceptions; the check is one comparison in the caller, the throw is apart.</summary>
internal static class VulkanResult
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Check(Result result)
    {
        if (result != Result.Success)
        {
            Fail(result);
        }
    }

    /// <summary>The result's name as the Vulkan specification writes it, or its number for the rare ones.</summary>
    public static string Name(Result result)
    {
        switch (result)
        {
            case Result.Success:
                return "VK_SUCCESS";
            case Result.NotReady:
                return "VK_NOT_READY";
            case Result.Timeout:
                return "VK_TIMEOUT";
            case Result.Incomplete:
                return "VK_INCOMPLETE";
            case Result.SuboptimalKhr:
                return "VK_SUBOPTIMAL_KHR";
            case Result.ErrorOutOfHostMemory:
                return "VK_ERROR_OUT_OF_HOST_MEMORY";
            case Result.ErrorOutOfDeviceMemory:
                return "VK_ERROR_OUT_OF_DEVICE_MEMORY";
            case Result.ErrorInitializationFailed:
                return "VK_ERROR_INITIALIZATION_FAILED";
            case Result.ErrorDeviceLost:
                return "VK_ERROR_DEVICE_LOST";
            case Result.ErrorMemoryMapFailed:
                return "VK_ERROR_MEMORY_MAP_FAILED";
            case Result.ErrorLayerNotPresent:
                return "VK_ERROR_LAYER_NOT_PRESENT";
            case Result.ErrorExtensionNotPresent:
                return "VK_ERROR_EXTENSION_NOT_PRESENT";
            case Result.ErrorFeatureNotPresent:
                return "VK_ERROR_FEATURE_NOT_PRESENT";
            case Result.ErrorIncompatibleDriver:
                return "VK_ERROR_INCOMPATIBLE_DRIVER";
            case Result.ErrorTooManyObjects:
                return "VK_ERROR_TOO_MANY_OBJECTS";
            case Result.ErrorFormatNotSupported:
                return "VK_ERROR_FORMAT_NOT_SUPPORTED";
            case Result.ErrorSurfaceLostKhr:
                return "VK_ERROR_SURFACE_LOST_KHR";
            case Result.ErrorNativeWindowInUseKhr:
                return "VK_ERROR_NATIVE_WINDOW_IN_USE_KHR";
            case Result.ErrorOutOfDateKhr:
                return "VK_ERROR_OUT_OF_DATE_KHR";
            default:
                return ((int)result).ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>The exception for a failed result, with the message given or the usual one.</summary>
    public static GraphicsException ToException(Result result, string? message)
    {
        string name = Name(result);
        bool lost = result == Result.ErrorDeviceLost;
        bool memory = result == Result.ErrorOutOfHostMemory || result == Result.ErrorOutOfDeviceMemory;
        string text = "Vulkan call failed: " + name + ".";
        if (message != null)
        {
            text = message;
        }

        return new GraphicsException((int)result, name, lost, memory, text);
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Fail(Result result)
    {
        throw ToException(result, null);
    }
}
