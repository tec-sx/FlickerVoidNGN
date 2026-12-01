using Avalonia;

namespace FlickerVoid.Engine.Ui.Surfaces;

/// <summary>Finds where two drawings of the same size differ.</summary>
internal static class PixelChanges
{
    /// <summary>The smallest rectangle holding every pixel that differs between two BGRA drawings; empty when none does.</summary>
    public static PixelRect Find(ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> previous, int width, int height)
    {
        int stride = width * 4;
        int top = -1;
        int bottom = -1;
        int left = width;
        int right = -1;
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> row = pixels.Slice(y * stride, stride);
            ReadOnlySpan<byte> before = previous.Slice(y * stride, stride);
            int first = row.CommonPrefixLength(before);
            if (first == stride)
            {
                continue;
            }

            if (top < 0)
            {
                top = y;
            }

            bottom = y;
            left = Math.Min(left, first / 4);
            int last = FindLastDifference(row, before);
            right = Math.Max(right, last / 4);
        }

        if (top < 0)
        {
            return default;
        }

        return new PixelRect(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>The last byte at which two rows of the same length differ, comparing from the end in blocks.</summary>
    private static int FindLastDifference(ReadOnlySpan<byte> row, ReadOnlySpan<byte> before)
    {
        const int Block = 64;
        int end = row.Length;
        while (end > 0)
        {
            int start = Math.Max(0, end - Block);
            if (!row[start..end].SequenceEqual(before[start..end]))
            {
                for (int index = end - 1; index >= start; index--)
                {
                    if (row[index] != before[index])
                    {
                        return index;
                    }
                }
            }

            end = start;
        }

        return -1;
    }
}
