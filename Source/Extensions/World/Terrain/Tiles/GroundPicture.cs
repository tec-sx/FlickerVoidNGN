using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Tiles;

/// <summary>
/// The whole ground's colour from above, a texel every two cells, which the scene shows whatever stands on the ground
/// (<see cref="RenderScene.GroundColor"/>). While the ground changes it is sent to the GPU a few times a second, as it goes whole.
/// </summary>
internal sealed class GroundPicture
{
    /// <summary>Texels a side of a tile.</summary>
    public const int TileTexels = TerrainGrid.TileCells / 2;

    private const float SecondsApart = 0.25f;

    private readonly GraphicsManager _graphics;
    private readonly RenderScene _scene;
    private uint[] _texels = Array.Empty<uint>();
    private int _width;
    private int _depth;
    private Texture? _picture;
    private bool _isStale;
    private float _age;

    public GroundPicture(GraphicsManager graphics, RenderScene scene)
    {
        _graphics = graphics;
        _scene = scene;
    }

    /// <summary>What the picture holds, row by row, whether it was sent or not.</summary>
    public ReadOnlySpan<uint> Texels
    {
        get
        {
            return _texels;
        }
    }

    /// <summary>Whether the GPU's picture is behind.</summary>
    public bool IsStale
    {
        get
        {
            return _isStale;
        }
    }

    public void Begin(TerrainGrid grid)
    {
        _width = grid.TilesX * TileTexels;
        _depth = grid.TilesZ * TileTexels;
        _texels = new uint[_width * _depth];
        _age = SecondsApart;
    }

    /// <summary>Writes a tile's texels anew, each the colour of the sample in its middle.</summary>
    public void Write(TerrainGrid grid, int tileX, int tileZ)
    {
        ReadOnlySpan<TerrainLayer> layers = grid.Head.Layers;
        for (int row = 0; row < TileTexels; row++)
        {
            int z = (((tileZ * TileTexels) + row) * 2) + 1;
            Span<uint> texels = _texels.AsSpan((((tileZ * TileTexels) + row) * _width) + (tileX * TileTexels), TileTexels);
            for (int column = 0; column < TileTexels; column++)
            {
                int x = (((tileX * TileTexels) + column) * 2) + 1;
                Vector3 color = grid.GetSampleColor((z * grid.SamplesX) + x, layers);
                uint texel = Srgb.Pack(color);
                if (grid.IsInHole(x, z))
                {
                    texel &= 0x00FFFFFF;
                }

                texels[column] = texel;
            }
        }

        _isStale = true;
    }

    /// <summary>Lays the picture where the ground is and sends it when it changed and was not sent a moment ago.</summary>
    public void Show(TerrainGrid grid, float seconds)
    {
        _scene.GroundColorRect = new Vector4(grid.Origin.X, grid.Origin.Z, 1 / ((grid.SamplesX - 1) * grid.Cell), 1 / ((grid.SamplesZ - 1) * grid.Cell));
        _age += seconds;
        if (!_isStale || _age < SecondsApart)
        {
            return;
        }

        TextureDescription description = new TextureDescription(_width, _depth, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        description.Name = "Terrain colour";
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(_texels.AsSpan());
        GpuTexture contents = _graphics.Device.CreateTexture(in description, bytes);
        if (_picture is null)
        {
            _picture = _graphics.Textures.Add("Terrain/Colour", contents);
        }
        else
        {
            _graphics.Textures.Update(_picture, contents);
        }

        _scene.GroundColor = _picture.Handle;
        _isStale = false;
        _age = 0;
    }

    public void End()
    {
        _picture?.Dispose();
        _picture = null;
        _isStale = false;
        _scene.GroundColor = TextureHandle.None;
        _scene.GroundColorRect = Vector4.Zero;
    }
}
