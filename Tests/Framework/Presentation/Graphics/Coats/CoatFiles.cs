using Straylight.Engine.Graphics.Scene;

namespace Straylight.Framework.Graphics.Tests.Coats;

/// <summary>Coats painted in code, and what is in their files.</summary>
internal static class CoatFiles
{
    /// <summary>Layer 1 all over what faces up, from the origin on along x, so many bricks of 80 cm.</summary>
    public static Coat MakeFloor(int bricks)
    {
        Coat coat = new Coat();
        for (int across = 0; across < bricks; across++)
        {
            int brick = coat.Add(Coat.KeyOf(2, across, 0, 0));
            int channel = coat.AddLayer(brick, 1);
            Span<byte> samples = coat.GetSamples(brick);
            for (int corner = 0; corner < Coat.BrickCorners; corner++)
            {
                samples[(corner * Coat.BrickLayers) + channel] = 255;
            }

            coat.MarkChanged(brick);
        }

        return coat;
    }

    public static byte[] Write(Coat coat)
    {
        using MemoryStream stream = new MemoryStream();
        coat.Save(stream);
        return stream.ToArray();
    }
}
