using Straylight.Engine.Managers.Sound.Mixing;

namespace Straylight.Engine.Managers.Sound.Tests;

public sealed class ReverbTests
{
    [Fact]
    public void RingsOnAfterASoundHasStopped()
    {
        Reverb reverb = new Reverb();
        reverb.Size = 0.5f;

        TailEnergy(reverb, 1).Should().BeGreaterThan(1);
    }

    [Fact]
    public void AddsNothingWithoutAWetMix()
    {
        Reverb reverb = new Reverb();

        TailEnergy(reverb, 0).Should().Be(0);
    }

    [Fact]
    public void RingsLongerInABiggerRoom()
    {
        Reverb closet = new Reverb();
        closet.Size = 0;
        Reverb hall = new Reverb();
        hall.Size = 1;

        double closetTail = TailEnergy(closet, 1);
        double hallTail = TailEnergy(hall, 1);

        hallTail.Should().BeGreaterThan(closetTail * 2);
    }

    [Fact]
    public void DiffersBetweenTheEars()
    {
        Reverb reverb = new Reverb();
        reverb.Size = 0.5f;
        float[] input = new float[AudioFormat.BlockFrames * 2];
        input[0] = 1;
        input[1] = 1;
        float[] output = new float[AudioFormat.BlockFrames * 2];

        reverb.Process(input, output, 1);
        for (int block = 0; block < 5; block++)
        {
            Array.Clear(input);
            reverb.Process(input, output, 1);
        }

        float[] left = SoundManagerTestsBuilder.LeftOf(output);
        float[] right = new float[left.Length];
        for (int frame = 0; frame < right.Length; frame++)
        {
            right[frame] = output[(frame * 2) + 1];
        }

        left.Should().NotEqual(right);
    }

    private static double TailEnergy(Reverb reverb, float wet)
    {
        float[] impulse = new float[AudioFormat.BlockFrames * 2];
        impulse[0] = 1;
        impulse[1] = 1;
        float[] silence = new float[AudioFormat.BlockFrames * 2];
        float[] output = new float[AudioFormat.BlockFrames * 2];
        reverb.Process(impulse, output, wet);
        double tail = 0;
        for (int block = 0; block < 200; block++)
        {
            Array.Clear(output);
            reverb.Process(silence, output, wet);
            for (int index = 0; index < output.Length; index++)
            {
                tail += Math.Abs(output[index]);
            }
        }

        return tail;
    }
}
