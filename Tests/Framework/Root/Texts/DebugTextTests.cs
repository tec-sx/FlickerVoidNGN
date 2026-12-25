using System.Text;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Tests.Texts;

public sealed class DebugTextTests
{
    [Fact]
    public void AShorterTextEndsWhereItEndsForAReaderThatStopsAtAZero()
    {
        DebugText text = new DebugText();
        text.Add("a longer panel").End();
        _ = text.Bytes;
        text.CutTo();
        text.Add("keys");

        ReadOnlySpan<byte> bytes = text.Bytes;

        ref byte last = ref System.Runtime.InteropServices.MemoryMarshal.GetReference(bytes);
        System.Runtime.CompilerServices.Unsafe.Add(ref last, bytes.Length).Should().Be(0);
        bytes.Length.Should().Be(4);
    }

    [Fact]
    public void PutsLinesTogetherFromWordsAndNumbers()
    {
        DebugText text = new DebugText();

        text.Add("Voices ").Add(3).Add(", ").Add(1.25, "0.0").Add(" ms").End();
        text.End();
        text.AddTime("Pose", 0.5).End();

        Shown(text).Should().Be("Voices 3, 1.3 ms\n\nPose              500.0 µs\n");
    }

    [Fact]
    public void CutsBackAndCutsOffWhatDoesNotFit()
    {
        DebugText text = new DebugText();
        text.Add("Kept").End();
        int kept = text.Bytes.Length;
        text.Add("Gone").End();
        text.CutTo(kept);
        string cut = Shown(text);
        string row = new string('x', 100);

        for (int i = 0; i < 200; i++)
        {
            text.AddTime(row, 1).End();
        }

        cut.Should().Be("Kept\n");
        text.Bytes.Length.Should().BeInRange(8000, 8192);
        text.CutTo();
        text.Bytes.Length.Should().Be(0);
    }

    private static string Shown(DebugText text)
    {
        return Encoding.UTF8.GetString(text.Bytes);
    }
}
