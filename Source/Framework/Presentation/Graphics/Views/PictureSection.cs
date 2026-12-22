using System;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Presentation.Graphics.Views;

/// <summary>The save section <c>picture</c>: a small picture of the main view as the save was written, for a list of saves to show. A load leaves it alone.</summary>
public sealed class PictureSection : SaveSection
{
    public const string Key = "picture";

    /// <summary>Its height in pixels; its width follows the view's shape.</summary>
    public const int Height = 216;

    private readonly Renderer _renderer;

    public PictureSection(Renderer renderer)
    {
        _renderer = renderer;
    }

    public override string Name
    {
        get
        {
            return Key;
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    /// <summary>The save's picture, or null when it has none.</summary>
    public static SmallPicture? Find(SaveManager saves, string slot)
    {
        ReadOnlySpan<byte> pixels = saves.ReadSection(slot, Key);
        int width = pixels.Length / (Height * 3);
        if (width == 0)
        {
            return null;
        }

        return new SmallPicture(width, Height, pixels.ToArray());
    }

    public override void Write(SaveWriter writer)
    {
        SmallPicture? picture = _renderer.TakePicture(Height);
        if (picture is not null)
        {
            writer.WriteRaw(picture.Pixels);
        }
    }

    public override void Read(ref SaveReader reader, int version)
    {
    }
}
