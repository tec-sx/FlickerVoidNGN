using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Textures;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework;

namespace Straylight.Extensions.Terrain.Tests.Tiles;

/// <summary>
/// One tile of ground seen from straight above by a square camera eight metres across, off screen, drawn with the extension's own
/// material unless told otherwise; its picture is read back as linear colours.
/// </summary>
public sealed class GroundMasterTestsBuilder : IDisposable
{
    public const int Size = 192;
    public const float Across = 8;

    private const int Frames = 6;

    private readonly TerrainTableTestsBuilder _ground = new TerrainTableTestsBuilder();

    public GroundMasterTestsBuilder()
    {
        _ground.WithView(Size, Size);
    }

    public TerrainTableTestsBuilder Ground
    {
        get
        {
            return _ground;
        }
    }

    public GroundMasterTestsBuilder WithMaterial(string path, string text)
    {
        _ground.WithFiles(path, text).WithMaterial(path);
        return this;
    }

    public TerrainTable Build()
    {
        TerrainTable table = _ground.Build();
        LookAt(new Vector3(16, 0, 16));
        return table;
    }

    /// <summary>Looks down at a place, north up.</summary>
    public void LookAt(Vector3 place)
    {
        Vector3 from = place + new Vector3(0, 60, 0);
        Matrix4x4 view = Matrix4x4.CreateLookAt(from, place, -Vector3.UnitZ);
        CameraProjection lens = CameraProjection.Orthographic(Across, 0.1f, 200);
        _ground.Game.Graphics!.MainView.Camera = new CameraSetup(in lens, in view, from);
    }

    /// <summary>Lays one tone and damp over the whole ground.</summary>
    public void Tone(byte red, byte green, byte blue, byte damp)
    {
        TerrainTable table = _ground.Table;
        table.Tone.Fill((uint)(red | (green << 8) | (blue << 16) | (damp << 24)));
        table.MarkChanged(0, 0, table.SamplesX - 1, table.SamplesZ - 1, TerrainDataType.Tone);
        table.SettleNow();
    }

    /// <summary>Lays a mood over the day whose leaves have turned and fallen so far, from 0 to 1.</summary>
    public void SetSeason(int turned, int fallen)
    {
        string path = "Season" + turned + fallen + ".slmood";
        if (!_ground.Files.Exists(path))
        {
            _ground.Files.Add(path, "{ \"leafTurn\": " + turned + ", \"leafFall\": " + fallen + " }");
        }

        _ground.Game.Direction!.TopMood = path;
    }

    /// <summary>The picture after a few frames, row by row, linear.</summary>
    public Vector3[] Draw()
    {
        Game game = _ground.Game;
        _ground.Run(Frames);
        GpuTexture texture = game.Graphics!.MainView.Target!;
        GraphicsDevice device = game.Engine.Graphics!.Device;
        int pitch = texture.Description.Format.GetCopyRowPitch(Size);
        BufferDescription description = new BufferDescription((long)pitch * Size, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(description);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(texture, ResourceState.CopySource);
        commands.CopyTextureToBuffer(texture, readback, 0, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        Vector3[] pixels = new Vector3[Size * Size];
        byte[] row = new byte[Size * 4];
        for (int y = 0; y < Size; y++)
        {
            readback.Read(row, (long)y * pitch);
            for (int x = 0; x < Size; x++)
            {
                pixels[(y * Size) + x] = new Vector3(ToLinear(row[x * 4]), ToLinear(row[(x * 4) + 1]), ToLinear(row[(x * 4) + 2]));
            }
        }

        return pixels;
    }

    /// <summary>The mean colour of the picture drawn now.</summary>
    public Vector3 DrawMean()
    {
        return Mean(Draw(), 0, Size);
    }

    /// <summary>The mean colour of a picture's columns, from the first to before the last.</summary>
    public static Vector3 Mean(Vector3[] pixels, int first, int last)
    {
        Vector3 sum = Vector3.Zero;
        for (int y = 0; y < Size; y++)
        {
            for (int x = first; x < last; x++)
            {
                sum += pixels[(y * Size) + x];
            }
        }

        return sum / (Size * (last - first));
    }

    /// <summary>How alike the picture's detail is to itself so many pixels aside: 1 the same, 0 nothing in common.</summary>
    public static float AlikeAside(Vector3[] pixels, int aside)
    {
        float[] detail = Detail(pixels);
        double both = 0;
        double first = 0;
        double second = 0;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x + aside < Size; x++)
            {
                double a = detail[(y * Size) + x];
                double b = detail[(y * Size) + x + aside];
                both += a * b;
                first += a * a;
                second += b * b;
            }
        }

        return (float)(both / Math.Sqrt(first * second));
    }

    public void Dispose()
    {
        _ground.Dispose();
    }

    // What a pixel's brightness has over the mean of those within a few pixels of it, so broad patches count for nothing.
    private static float[] Detail(Vector3[] pixels)
    {
        const int Reach = 4;
        float[] detail = new float[pixels.Length];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float sum = 0;
                int count = 0;
                for (int row = Math.Max(y - Reach, 0); row <= Math.Min(y + Reach, Size - 1); row++)
                {
                    for (int column = Math.Max(x - Reach, 0); column <= Math.Min(x + Reach, Size - 1); column++)
                    {
                        sum += pixels[(row * Size) + column].Y;
                        count++;
                    }
                }

                detail[(y * Size) + x] = pixels[(y * Size) + x].Y - (sum / count);
            }
        }

        return detail;
    }

    private static float ToLinear(byte value)
    {
        float shown = value / 255f;
        return shown <= 0.04045f ? shown / 12.92f : MathF.Pow((shown + 0.055f) / 1.055f, 2.4f);
    }
}
