using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using SkiaSharp;

using Straylight.Editor.Assets.Materials;
using Straylight.Editor.Core.Environments;
using Straylight.Engine.Graphics.Materials;

namespace Straylight.Editor.Assets;

/// <summary>Reads and samples one version of a tile's source, including any glTF buffers beside it.</summary>
internal sealed class ThumbnailSource
{
    internal const int Width = 128;
    internal const int Height = 96;

    private static readonly JsonDocumentOptions PlantOptions = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly string _path;
    private readonly CancellationToken _stop;
    private readonly List<FileInfo> _files = new List<FileInfo>();
    private long _remaining = 128 * 1024 * 1024;

    internal ThumbnailSource(string path, CancellationToken stop)
    {
        _path = path;
        _stop = stop;
    }

    /// <summary>What a plant's file says, for the UI's thread to draw with the game; null for any other source.</summary>
    internal string? PlantText { get; private set; }

    internal bool IsCurrent()
    {
        foreach (FileInfo file in _files)
        {
            FileInfo current = new FileInfo(file.FullName);
            if (file.Exists != current.Exists || file.LastWriteTimeUtc != current.LastWriteTimeUtc
                || (file.Exists && file.Length != current.Length))
            {
                return false;
            }
        }

        return _files.Count > 0;
    }

    private FileStream Open(string path)
    {
        _stop.ThrowIfCancellationRequested();
        FileInfo file = new FileInfo(path);
        file.Refresh();
        _files.Add(file);
        if (!file.Exists)
        {
            throw new FileNotFoundException(path);
        }

        _remaining -= file.Length;
        if (_remaining < 0)
        {
            throw new InvalidDataException("Source too large for a thumbnail.");
        }

        return file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    }

    private ArraySegment<byte> ReadBuffer(string uri)
    {
        string directory = Path.GetDirectoryName(_path)!;
        string name = Uri.UnescapeDataString(uri);
        string path = Path.GetFullPath(name, directory);
        string relative = Path.GetRelativePath(directory, path);
        if (Path.IsPathRooted(relative) || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Expected a local model resource.");
        }

        using FileStream stream = Open(path);
        byte[] data = ReadBytes(stream);
        return new ArraySegment<byte>(data);
    }

    private byte[] ReadBytes(Stream stream)
    {
        byte[] data = new byte[stream.Length];
        int offset = 0;
        while (offset < data.Length)
        {
            _stop.ThrowIfCancellationRequested();
            int count = Math.Min(65536, data.Length - offset);
            stream.ReadExactly(data, offset, count);
            offset += count;
        }

        return data;
    }

    internal uint[] Render()
    {
        using FileStream stream = Open(_path);
        string extension = Path.GetExtension(_path);
        if (extension.Equals(".glb", StringComparison.OrdinalIgnoreCase) || extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            return ModelThumbnail.Draw(stream, ReadBuffer, _stop);
        }

        if (extension.Equals(".slenv", StringComparison.OrdinalIgnoreCase))
        {
            using StreamReader reader = new StreamReader(stream);
            string text = reader.ReadToEnd();
            EnvironmentCurves curves = EnvironmentCurves.Read(text);
            return Lighting(curves);
        }

        if (extension.Equals(".slmat", StringComparison.OrdinalIgnoreCase))
        {
            byte[] contents = ReadBytes(stream);
            MaterialFile material = MaterialFiles.ReadMaterial(contents, _path);
            return Sphere(material.Parameters);
        }

        if (extension.Equals(".slfoliage", StringComparison.OrdinalIgnoreCase))
        {
            using StreamReader reader = new StreamReader(stream);
            string text = reader.ReadToEnd();
            using JsonDocument document = JsonDocument.Parse(text, PlantOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Expected a plant.");
            }

            PlantText = text;
            return Array.Empty<uint>();
        }

        return Image(stream);
    }

    /// <summary>Pixels of four bytes in the order red, green, blue, alpha as a tile's bitmap takes them.</summary>
    internal static uint[] Pack(byte[] pixels)
    {
        uint[] packed = new uint[pixels.Length / 4];
        for (int i = 0; i < packed.Length; i++)
        {
            int at = i * 4;
            packed[i] = ((uint)pixels[at + 3] << 24) | ((uint)pixels[at] << 16) | ((uint)pixels[at + 1] << 8) | pixels[at + 2];
        }

        return packed;
    }

    internal static unsafe Bitmap? CreateBitmap(uint[]? pixels)
    {
        if (pixels == null)
        {
            return null;
        }

        PixelSize size = new PixelSize(Width, Height);
        Avalonia.Vector dpi = new Avalonia.Vector(96, 96);
        fixed (uint* data = pixels)
        {
            return new Bitmap(PixelFormats.Bgra8888, AlphaFormat.Premul, (IntPtr)data, size, dpi, Width * 4);
        }
    }

    private uint[] Image(Stream stream)
    {
        using SKCodec codec = SKCodec.Create(stream) ?? throw new InvalidDataException();
        SKImageInfo original = codec.Info;
        float scale = Math.Min((float)Width / original.Width, (float)Height / original.Height);
        SKSizeI size = codec.GetScaledDimensions(scale);
        if ((long)size.Width * size.Height > 32 * 1024 * 1024)
        {
            throw new InvalidDataException("Image too large for a thumbnail.");
        }

        SKImageInfo info = new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using SKBitmap decoded = new SKBitmap(info);
        IntPtr data = decoded.GetPixels();
        if (codec.GetPixels(info, data) != SKCodecResult.Success)
        {
            throw new InvalidDataException();
        }

        _stop.ThrowIfCancellationRequested();
        int width = Math.Clamp((int)(original.Width * scale), 1, Width);
        int height = Math.Clamp((int)(original.Height * scale), 1, Height);
        SKSizeI target = new SKSizeI(width, height);
        SKSamplingOptions sampling = new SKSamplingOptions(SKFilterMode.Linear);
        using SKBitmap resized = decoded.Resize(target, sampling) ?? throw new InvalidDataException();
        uint[] pixels = new uint[Width * Height];
        ReadOnlySpan<byte> bytes = resized.GetPixelSpan();
        Span<uint> packed = pixels;
        Span<byte> destination = MemoryMarshal.AsBytes(packed);
        for (int y = 0; y < height; y++)
        {
            int row = y + (Height - height) / 2;
            int start = row * Width + (Width - width) / 2;
            ReadOnlySpan<byte> source = bytes.Slice(y * resized.RowBytes, width * 4);
            source.CopyTo(destination[(start * 4)..]);
        }

        return pixels;
    }

    private uint[] Lighting(EnvironmentCurves curves)
    {
        MoodValueSet values = new MoodValueSet();
        MoodValueInfo zenith = MoodValueInfo.Find("skyZenith")!;
        MoodValueInfo horizon = MoodValueInfo.Find("skyHorizon")!;
        MoodValueInfo sun = MoodValueInfo.Find("sunColor")!;
        MoodValueInfo intensity = MoodValueInfo.Find("sunIntensity")!;
        MoodValueInfo ambient = MoodValueInfo.Find("ambient")!;
        uint[] pixels = new uint[Width * Height];
        for (int x = 0; x < Width; x++)
        {
            _stop.ThrowIfCancellationRequested();
            float hour = x * EnvironmentCurves.DayHours / Width;
            curves.Apply(hour, values);
            Vector3 top = values.GetColor(zenith);
            Vector3 edge = values.GetColor(horizon);
            Vector3 light = values.GetColor(sun) * values.GetNumber(intensity);
            Vector3 ground = edge * values.GetNumber(ambient) + light * 0.22f;
            uint lit = Color(ground);
            for (int y = 0; y < Height; y++)
            {
                float amount = y / (Height * 0.7f);
                Vector3 sky = Vector3.Lerp(top, edge, amount);
                pixels[y * Width + x] = amount < 1 ? Color(sky) : lit;
            }
        }

        return pixels;
    }

    private static Vector3 ReadColor(Dictionary<string, JsonElement> parameters, string name, Vector3 fallback)
    {
        if (!parameters.TryGetValue(name, out JsonElement color))
        {
            return fallback;
        }

        float red = color[0].GetSingle();
        float green = color[1].GetSingle();
        float blue = color[2].GetSingle();
        return new Vector3(red, green, blue);
    }

    private static float ReadNumber(Dictionary<string, JsonElement> parameters, string name, float fallback)
    {
        if (parameters.TryGetValue(name, out JsonElement value))
        {
            return value.GetSingle();
        }

        return fallback;
    }

    private uint[] Sphere(Dictionary<string, JsonElement> parameters)
    {
        Vector3 tint = ReadColor(parameters, "tint", Vector3.One);
        Vector3 glow = ReadColor(parameters, "emissive", Vector3.Zero);
        glow *= ReadNumber(parameters, "emissiveIntensity", 1);
        float specular = ReadNumber(parameters, "specular", 0);
        float gloss = ReadNumber(parameters, "glossiness", 0.5f);
        Vector3 light = new Vector3(-0.48f, 0.64f, 0.6f);
        Vector3 highlight = Vector3.Normalize(light + Vector3.UnitZ);
        uint[] pixels = new uint[Width * Height];
        for (int y = 0; y < Height; y++)
        {
            _stop.ThrowIfCancellationRequested();
            for (int x = 0; x < Width; x++)
            {
                float u = (x + 0.5f - Width / 2) / 42;
                float v = (Height / 2 - y - 0.5f) / 42;
                float z = 1 - u * u - v * v;
                if (z < 0)
                {
                    continue;
                }

                float depth = MathF.Sqrt(z);
                Vector3 normal = new Vector3(u, v, depth);
                float diffuse = Vector3.Dot(normal, light);
                float shine = Vector3.Dot(normal, highlight);
                shine = Math.Max(shine, 0);
                shine = specular * MathF.Pow(shine, 4 + 128 * gloss);
                Vector3 color = tint * (0.11f + 0.85f * Math.Max(diffuse, 0)) + glow + Vector3.One * shine;
                pixels[y * Width + x] = Color(color);
            }
        }

        return pixels;
    }

    internal static uint Color(Vector3 linear)
    {
        Vector3 bounded = Vector3.Clamp(linear, Vector3.Zero, Vector3.One);
        Vector3 rgb = Vector3.SquareRoot(bounded) * 255;
        return 0xff000000u | ((uint)rgb.X << 16) | ((uint)rgb.Y << 8) | (uint)rgb.Z;
    }
}
