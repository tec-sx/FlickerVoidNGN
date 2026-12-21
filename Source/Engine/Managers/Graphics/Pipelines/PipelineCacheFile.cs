using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Text;

namespace Straylight.Engine.Managers.Graphics.Pipelines;

/// <summary>
/// The file a driver's compiled pipelines are kept in between runs: where it lies, its name, made of the GPU's vendor, its model and
/// the driver's cache id, so another GPU or a new driver starts a file of its own, and the check that a file's bytes begin as this
/// driver's cache does.
/// </summary>
internal static class PipelineCacheFile
{
    /// <summary>The bytes a cache begins with: the header's length, its version, the vendor, the model and the driver's cache id.</summary>
    public const int HeaderSize = 32;

    /// <summary>The bytes of the driver's cache id.</summary>
    public const int IdSize = 16;

    /// <summary>A file larger than this is started anew, so pipelines no shader asks for any more do not stay for ever: 64 megabytes.</summary>
    public const long MaxBytes = 64L << 20;

    private const uint HeaderVersionOne = 1;

    /// <summary>The folder of the caches: <c>Straylight/Cache/Pipelines</c> in the user's local application data.</summary>
    public static string GetUserFolder()
    {
        string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (data.Length == 0)
        {
            data = Path.GetTempPath();
        }

        string full = Path.GetFullPath(data);
        return Path.Combine(full, "Straylight", "Cache", "Pipelines");
    }

    /// <summary>The file's name for a GPU and its driver, such as <c>10DE-2D04-0123456789ABCDEF0123456789ABCDEF.cache</c>.</summary>
    public static string GetName(uint vendor, uint device, ReadOnlySpan<byte> id)
    {
        StringBuilder name = new StringBuilder(64);
        name.Append(vendor.ToString("X4", CultureInfo.InvariantCulture));
        name.Append('-');
        name.Append(device.ToString("X4", CultureInfo.InvariantCulture));
        name.Append('-');
        name.Append(Convert.ToHexString(id));
        name.Append(".cache");
        return name.ToString();
    }

    /// <summary>Whether the bytes begin with the header of a cache this GPU's driver wrote.</summary>
    public static bool IsFor(ReadOnlySpan<byte> bytes, uint vendor, uint device, ReadOnlySpan<byte> id)
    {
        if (bytes.Length < HeaderSize || id.Length != IdSize)
        {
            return false;
        }

        uint length = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(4));
        uint fileVendor = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(8));
        uint fileDevice = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(12));
        ReadOnlySpan<byte> fileId = bytes.Slice(16, IdSize);
        bool header = length == HeaderSize && version == HeaderVersionOne;
        return header && fileVendor == vendor && fileDevice == device && fileId.SequenceEqual(id);
    }
}
