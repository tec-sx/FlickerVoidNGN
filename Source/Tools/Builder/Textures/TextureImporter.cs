using System.Text.Json;

using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Serialization;
using FlickerVoid.Tools.Builder.Importing;

using StbImageSharp;

namespace FlickerVoid.Tools.Builder.Textures;

/// <summary>
/// Makes an image (PNG, JPEG, TGA or BMP) an sRGB texture with its full mip chain, in <c>Name.dds</c>: as its
/// <c>Name.png.sltexture</c> settings say, when it has them (cropped, shrunk, tinted, BC7 or uncompressed, or a 16-bit linear
/// mask), else whole as BC7; and its relief from its brightness, in <c>Name.relief.dds</c>, when its settings ask for one.
/// </summary>
public sealed class TextureImporter : IAssetImporter
{
    public string Name => "Texture";

    public int Version => 5;

    public IReadOnlyList<string> Extensions { get; } = [".png", ".jpg", ".jpeg", ".tga", ".bmp"];

    public void Import(AssetImportContext context)
    {
        TextureSettings settings = ReadSettings(context);
        byte[] encoded = File.ReadAllBytes(context.SourceFullPath);
        if (settings.Mask)
        {
            DdsImage mask = MaskDecoder.Decode(encoded);
            Write(context, mask);
            return;
        }

        ImageResult decoded = ImageResult.FromMemory(encoded, ColorComponents.RedGreenBlueAlpha);
        TextureEdits source = new(decoded.Data, decoded.Width, decoded.Height);
        TextureEdits edited = source.Apply(settings);
        DdsImage image;
        if (settings.Compression == TextureCompression.None)
        {
            byte[] data = edited.WithMips(out int levels);
            image = new DdsImage(edited.Width, edited.Height, PixelFormat.Rgba8UNormSrgb, levels, data);
        }
        else
        {
            image = context.Textures.Compress(edited.Rgba, edited.Width, edited.Height, PixelFormat.Bc7UNormSrgb);
        }

        Write(context, image);
        if (settings.Relief)
        {
            byte[] heights = RaiseRelief(edited.Rgba);
            DdsImage relief = context.Textures.Compress(heights, edited.Width, edited.Height, PixelFormat.Bc7UNorm);
            Write(context, relief, ".relief.dds");
        }
    }

    /// <summary>The image's brightness as grey heights, the brightest paint highest.</summary>
    private static byte[] RaiseRelief(byte[] rgba)
    {
        byte[] heights = new byte[rgba.Length];
        for (int texel = 0; texel < rgba.Length; texel += 4)
        {
            float brightness = (0.2126f * rgba[texel]) + (0.7152f * rgba[texel + 1]) + (0.0722f * rgba[texel + 2]);
            byte height = (byte)MathF.Round(brightness);
            heights[texel] = height;
            heights[texel + 1] = height;
            heights[texel + 2] = height;
            heights[texel + 3] = 255;
        }

        return heights;
    }

    private static void Write(AssetImportContext context, DdsImage image, string extension = ".dds")
    {
        string outputPath = Path.ChangeExtension(context.SourcePath, extension);
        string fullOutputPath = context.GetOutputPath(outputPath);
        using FileStream output = File.Create(fullOutputPath);
        image.Write(output);
    }

    /// <summary>The image's settings, recorded as a dependency whether or not they exist, so adding them builds it again.</summary>
    private static TextureSettings ReadSettings(AssetImportContext context)
    {
        string fullPath = context.SourceFullPath + ContentFiles.TextureSettings;
        context.AddDependency(fullPath);
        if (!File.Exists(fullPath))
        {
            return new TextureSettings();
        }

        using FileStream stream = File.OpenRead(fullPath);
        TextureSettings? settings = JsonSerializer.Deserialize(stream, RenderingJsonContext.Default.TextureSettings);
        return settings ?? new TextureSettings();
    }
}
