using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Tests.Scene;

/// <summary>Coats of bricks spread over all six sides and both ways from the origin, some with several layers.</summary>
internal static class CoatTestsBuilder
{
    public static uint KeyOf(int number)
    {
        return Coat.KeyOf(number % 6, (number / 6 % 11) - 5, (number / 66 % 5) - 2, (number / 330) - 1);
    }

    /// <summary>So many bricks, added first to last or, for a step under 0, last to first; what is in each goes by its number.</summary>
    public static Coat BuildPainted(int bricks, int step)
    {
        Coat coat = new Coat(0.05f, new Vector3(1, 2, 0.5f));
        int number = step > 0 ? 0 : bricks - 1;
        for (int i = 0; i < bricks; i++)
        {
            int brick = coat.Add(KeyOf(number));
            int layers = (number % Coat.BrickLayers) + 1;
            for (int layer = 0; layer < layers; layer++)
            {
                int channel = coat.AddLayer(brick, (layer * 3) + 1 + (number % 4));
                Span<byte> samples = coat.GetSamples(brick);
                for (int corner = 0; corner < Coat.BrickCorners; corner++)
                {
                    samples[(corner * Coat.BrickLayers) + channel] = (byte)((corner * (layer + 1)) + number + 1);
                }
            }

            number += step;
        }

        return coat;
    }

    /// <summary>What faces +z, 10 bricks wide and 5 high, stained from its foot up, less and less.</summary>
    public static Coat BuildStain()
    {
        Coat coat = new Coat();
        for (int up = 0; up < 5; up++)
        {
            for (int across = 0; across < 10; across++)
            {
                int brick = coat.Add(Coat.KeyOf(4, across, up, 0));
                coat.AddLayer(brick, 1);
                Span<byte> samples = coat.GetSamples(brick);
                for (int corner = 0; corner < Coat.BrickCorners; corner++)
                {
                    int row = corner / Coat.CornersAcross % Coat.CornersAcross;
                    float height = (up * Coat.CellsAcross) + row;
                    samples[corner * Coat.BrickLayers] = (byte)(255 * MathF.Max(1 - (height / 40), 0));
                }
            }
        }

        return coat;
    }

    /// <summary>
    /// Paints a layer on one of the ways a surface faces: every brick that holds some of the box, as much at each of its corners as
    /// the function says of the corner's place in the thing's space.
    /// </summary>
    public static void Fill(Coat coat, int side, Bounds box, int layer, Func<Vector3, float> amount)
    {
        Vector3 least = TurnTo(side, coat.ToCells(box.Min));
        Vector3 most = TurnTo(side, coat.ToCells(box.Max));
        for (int deep = BrickOf(least.Z, Coat.CellsDeep); deep <= BrickOf(most.Z, Coat.CellsDeep); deep++)
        {
            for (int up = BrickOf(least.Y, Coat.CellsAcross); up <= BrickOf(most.Y, Coat.CellsAcross); up++)
            {
                for (int across = BrickOf(least.X, Coat.CellsAcross); across <= BrickOf(most.X, Coat.CellsAcross); across++)
                {
                    int brick = coat.Add(Coat.KeyOf(side, across, up, deep));
                    int channel = coat.AddLayer(brick, layer);
                    Span<byte> samples = coat.GetSamples(brick);
                    for (int corner = 0; corner < Coat.BrickCorners; corner++)
                    {
                        int x = (across * Coat.CellsAcross) + (corner % Coat.CornersAcross);
                        int y = (up * Coat.CellsAcross) + (corner / Coat.CornersAcross % Coat.CornersAcross);
                        int z = (deep * Coat.CellsDeep) + (corner / (Coat.CornersAcross * Coat.CornersAcross));
                        Vector3 cells = TurnTo(side, new Vector3(x, y, z));
                        Vector3 place = (cells - new Vector3(Coat.Offset)) * coat.Cell / coat.Scale;
                        samples[(corner * Coat.BrickLayers) + channel] = (byte)MathF.Round(Math.Clamp(amount(place), 0, 1) * 255);
                    }

                    coat.MarkChanged(brick);
                }
            }
        }
    }

    /// <summary>A place along the thing's axes as a side counts it, across, up and deep, and back again.</summary>
    public static Vector3 TurnTo(int side, Vector3 place)
    {
        return (side / 2) switch
        {
            0 => new Vector3(place.Z, place.Y, place.X),
            1 => new Vector3(place.X, place.Z, place.Y),
            _ => place,
        };
    }

    private static int BrickOf(float cells, int size)
    {
        return (int)MathF.Floor(cells / size);
    }

    public static byte[] Save(Coat coat)
    {
        using MemoryStream stream = new MemoryStream();
        coat.Save(stream);
        return stream.ToArray();
    }

    public static Coat Read(byte[] file)
    {
        using MemoryStream stream = new MemoryStream(file);
        return Coat.Read(stream);
    }

    /// <summary>Gives a brick layers in an order no caller can.</summary>
    public static void BreakLayers(Coat coat, int brick, ushort layers)
    {
        coat.SetLayers(brick, layers);
    }

    public static void ShouldBeNear(Vector3 value, Vector3 expected)
    {
        Vector3.Distance(value, expected).Should().BeLessThan(1e-4f, "{0} is wanted, and this is {1}", expected, value);
    }
}
