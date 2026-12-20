namespace Straylight.Engine.Managers.Sound.Tests;

/// <summary>Finds an Ogg file's pages and seals one again after a test changed its bytes, as Ogg checks each page's sum.</summary>
internal static class OggPage
{
    /// <summary>Where the file's last page starts.</summary>
    public static int FindLast(byte[] file)
    {
        int at = 0;
        int last = 0;
        while (at + 27 <= file.Length && file[at] == 'O' && file[at + 1] == 'g' && file[at + 2] == 'g' && file[at + 3] == 'S')
        {
            last = at;
            at += GetLength(file, at);
        }

        return last;
    }

    /// <summary>Writes the sum of the page that starts at <paramref name="at"/> anew.</summary>
    public static void Seal(byte[] file, int at)
    {
        int length = GetLength(file, at);
        file[at + 22] = 0;
        file[at + 23] = 0;
        file[at + 24] = 0;
        file[at + 25] = 0;
        uint sum = 0;
        for (int index = 0; index < length; index++)
        {
            sum ^= (uint)file[at + index] << 24;
            for (int bit = 0; bit < 8; bit++)
            {
                if ((sum & 0x80000000) != 0)
                {
                    sum = (sum << 1) ^ 0x04C11DB7;
                }
                else
                {
                    sum <<= 1;
                }
            }
        }

        BitConverter.TryWriteBytes(new Span<byte>(file, at + 22, 4), sum);
    }

    private static int GetLength(byte[] file, int at)
    {
        int segments = file[at + 26];
        int length = 27 + segments;
        for (int segment = 0; segment < segments; segment++)
        {
            length += file[at + 27 + segment];
        }

        return length;
    }
}
