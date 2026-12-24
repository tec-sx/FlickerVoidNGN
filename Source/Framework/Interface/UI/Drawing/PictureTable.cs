using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using StbImageSharp;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Elements.Drawings;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.UI.Drawing;

/// <summary>
/// The pictures the views show, on the GPU: files, read as they are first asked for, and the pixels models give, kept for as long as
/// somebody has them.
/// </summary>
internal sealed class PictureTable : ViewPictures, IDisposable
{
    /// <summary>Samples a picture that ends at its edges.</summary>
    public readonly GpuSampler Clamped;

    private readonly GpuSampler _wrapped;
    private readonly GraphicsDevice _device;
    private readonly ViewFiles _files;
    private readonly Dictionary<string, GpuTexture?> _read = new Dictionary<string, GpuTexture?>(StringComparer.Ordinal);
    private readonly List<GivenPicture> _given = new List<GivenPicture>();

    public PictureTable(GraphicsDevice device, ViewFiles files)
    {
        _device = device;
        _files = files;
        SamplerDescription description = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Clamp);
        Clamped = device.CreateSampler(description);
        description.AddressMode = SamplerAddressMode.Wrap;
        _wrapped = device.CreateSampler(description);
    }

    public override bool Find(object source, bool isTiled, out PaintPicture picture, out Vector2 size)
    {
        picture = default;
        size = Vector2.Zero;
        GpuTexture? texture = null;
        string? path = source as string;
        SmallPicture? pixels = source as SmallPicture;
        if (path != null)
        {
            texture = FindFile(path);
        }
        else if (pixels != null)
        {
            texture = FindGiven(pixels);
        }

        if (texture == null)
        {
            return false;
        }

        GpuSampler sampler = Clamped;
        if (isTiled)
        {
            sampler = _wrapped;
        }

        picture = new PaintPicture(texture, sampler);
        picture.IsPremultiplied = true;
        size = new Vector2(texture.Description.Width, texture.Description.Height);
        return true;
    }

    public override void Forget(string path)
    {
        GpuTexture? texture;
        if (_read.Remove(path, out texture) && texture != null)
        {
            texture.Dispose();
        }
    }

    public void Dispose()
    {
        foreach (GpuTexture? texture in _read.Values)
        {
            if (texture != null)
            {
                texture.Dispose();
            }
        }

        for (int i = 0; i < _given.Count; i++)
        {
            _given[i].Texture.Dispose();
        }

        _read.Clear();
        _given.Clear();
        Clamped.Dispose();
        _wrapped.Dispose();
    }

    private GpuTexture? FindFile(string path)
    {
        GpuTexture? texture;
        if (_read.TryGetValue(path, out texture))
        {
            return texture;
        }

        // Kept as none first, so one that is wrong is told once.
        _read.Add(path, null);
        byte[]? file = _files.ReadBytes(path);
        if (file == null)
        {
            throw new InvalidDataException("There is no picture " + path + ".");
        }

        ImageResult image;
        try
        {
            image = ImageResult.FromMemory(file, ColorComponents.RedGreenBlueAlpha);
        }
        catch (InvalidOperationException wrong)
        {
            throw new InvalidDataException(path + " is no picture that can be read: " + wrong.Message, wrong);
        }

        // Before the smaller sizes are made of it, so no colour of what is clear comes in at an edge.
        Premultiply(image.Data);
        texture = Create(path, image.Width, image.Height, image.Data);
        _read[path] = texture;
        return texture;
    }

    private GpuTexture FindGiven(SmallPicture pixels)
    {
        for (int i = _given.Count - 1; i >= 0; i--)
        {
            SmallPicture? source;
            if (!_given[i].Source.TryGetTarget(out source))
            {
                // Nobody has it any more, so no view shows it.
                _given[i].Texture.Dispose();
                _given.RemoveAt(i);
            }
            else if (ReferenceEquals(source, pixels))
            {
                return _given[i].Texture;
            }
        }

        byte[] solid = new byte[pixels.Width * pixels.Height * 4];
        for (int from = 0, to = 0; to < solid.Length; from += 3, to += 4)
        {
            solid[to] = pixels.Pixels[from];
            solid[to + 1] = pixels.Pixels[from + 1];
            solid[to + 2] = pixels.Pixels[from + 2];
            solid[to + 3] = byte.MaxValue;
        }

        GivenPicture given = default;
        given.Source = new WeakReference<SmallPicture>(pixels);
        given.Texture = Create("Given picture", pixels.Width, pixels.Height, solid);
        _given.Add(given);
        return given.Texture;
    }

    private GpuTexture Create(string name, int width, int height, byte[] pixels)
    {
        int levels = TextureDescription.CountMipLevels(width, height);
        TextureUsage usage = TextureUsage.ShaderRead;
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNorm, usage, levels);
        description.Name = name;
        return _device.CreateTexture(description, pixels);
    }

    private static void Premultiply(byte[] pixels)
    {
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int alpha = pixels[i + 3];
            if (alpha != byte.MaxValue)
            {
                pixels[i] = (byte)(((pixels[i] * alpha) + 127) / 255);
                pixels[i + 1] = (byte)(((pixels[i + 1] * alpha) + 127) / 255);
                pixels[i + 2] = (byte)(((pixels[i + 2] * alpha) + 127) / 255);
            }
        }
    }

    private struct GivenPicture
    {
        public WeakReference<SmallPicture> Source;
        public GpuTexture Texture;
    }
}
