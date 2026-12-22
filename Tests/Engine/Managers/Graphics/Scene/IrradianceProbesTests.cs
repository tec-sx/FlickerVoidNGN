using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Tests.Scene;

public sealed class IrradianceProbesTests
{
    [Fact]
    public void CountsProbesAlongXFirst()
    {
        IrradianceProbes probes = new IrradianceProbes(3, 2, 4);

        probes.GetIndex(1, 0, 0).Should().Be(1);
        probes.GetIndex(0, 1, 0).Should().Be(3);
        probes.GetIndex(0, 0, 1).Should().Be(6);
        probes.Probes.Length.Should().Be(24);
    }

    [Fact]
    public void KeepsAnOctahedralMapOfDistancesForEachProbe()
    {
        IrradianceProbes probes = new IrradianceProbes(3, 2, 4);

        int texels = IrradianceProbes.DistanceSize * IrradianceProbes.DistanceSize;
        probes.Distances.Length.Should().Be(24 * texels);
        probes.Distances.Should().AllBeEquivalentTo(Vector2.One, "a probe that traced nothing sees nothing within its reach");
    }

    [Fact]
    public void ReadsBackWhatItSaved()
    {
        IrradianceProbes probes = new IrradianceProbes(2, 1, 2);
        IrradianceProbe even = IrradianceProbe.Even(new Vector3(0.1f, 0.2f, 0.3f));
        Array.Fill(probes.Probes, even);
        Array.Fill(probes.Distances, new Vector2(0.25f, 0.5f));
        using MemoryStream stream = new MemoryStream();

        probes.Save(stream);
        byte[] file = stream.ToArray();
        IrradianceProbes loaded = IrradianceProbes.Load(file);

        loaded.CountX.Should().Be(2);
        loaded.CountY.Should().Be(1);
        loaded.CountZ.Should().Be(2);
        loaded.Probes.Should().Equal(probes.Probes);
        loaded.Distances.Should().Equal(probes.Distances);
    }

    [Fact]
    public void RejectsFilesThatArentProbes()
    {
        byte[] file = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };

        Action load = () => IrradianceProbes.Load(file);

        load.Should().Throw<InvalidDataException>();
    }

    [Theory]
    [InlineData(-1, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, -2147483648)]
    [InlineData(2000, 2000, 2000)]
    [InlineData(65536, 65536, 1)]
    [InlineData(1000, 1, 1)]
    public void RefusesCountsAFileCannotHold(int countX, int countY, int countZ)
    {
        IrradianceProbes probes = new IrradianceProbes(1, 1, 1);
        using MemoryStream stream = new MemoryStream();
        probes.Save(stream);
        byte[] file = stream.ToArray();
        BitConverter.TryWriteBytes(new Span<byte>(file, 8, 4), countX);
        BitConverter.TryWriteBytes(new Span<byte>(file, 12, 4), countY);
        BitConverter.TryWriteBytes(new Span<byte>(file, 16, 4), countZ);

        Action load = () => IrradianceProbes.Load(file);

        load.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void RefusesLightThatIsNoNumber()
    {
        IrradianceProbes probes = new IrradianceProbes(1, 1, 1);
        using MemoryStream stream = new MemoryStream();
        probes.Save(stream);
        byte[] file = stream.ToArray();
        BitConverter.TryWriteBytes(new Span<byte>(file, 40, 4), float.NaN);

        Action load = () => IrradianceProbes.Load(file);

        load.Should().Throw<InvalidDataException>("one such probe would spread through every bounce of the light");
    }

    [Fact]
    public void AsksForABakeAgainOfFilesWithoutDistances()
    {
        IrradianceProbes probes = new IrradianceProbes(1, 1, 1);
        using MemoryStream stream = new MemoryStream();
        probes.Save(stream);
        byte[] file = stream.ToArray();
        file[4] = 1;

        Action load = () => IrradianceProbes.Load(file);

        load.Should().Throw<InvalidDataException>().WithMessage("*bake*again*");
    }

    [Fact]
    public void GivesAnEvenProbesIrradianceToEveryNormal()
    {
        IrradianceProbe probe = IrradianceProbe.Even(new Vector3(0.5f, 0.25f, 0));

        Vector3 up = probe.Evaluate(Vector3.UnitY);
        Vector3 down = probe.Evaluate(-Vector3.UnitY);

        up.Should().Be(new Vector3(0.5f, 0.25f, 0));
        down.Should().Be(up);
    }

    [Fact]
    public void PutsAProbeInTheMiddleOfEachEqualCell()
    {
        ProbeVolumes volumes = new ProbeVolumes();
        int row = volumes.Add(1, new Vector3(10, 0, 0), new Vector3(4, 2, 6), 3, 2, 4);

        Vector3 first = volumes.GetProbePosition(row, 0, 0, 0);
        Vector3 last = volumes.GetProbePosition(row, 2, 1, 3);
        Vector3 middle = volumes.GetProbePosition(row, 1, 0, 0);

        first.X.Should().BeApproximately(8 + (4f / 6), 1e-5f);
        first.Y.Should().BeApproximately(-0.5f, 1e-5f);
        first.Z.Should().BeApproximately(-2.25f, 1e-5f);
        last.X.Should().BeApproximately(12 - (4f / 6), 1e-5f);
        last.Y.Should().BeApproximately(0.5f, 1e-5f);
        last.Z.Should().BeApproximately(2.25f, 1e-5f);
        middle.X.Should().BeApproximately(10, 1e-5f);
    }

    [Fact]
    public void PutsALoneProbeInTheMiddle()
    {
        ProbeVolumes volumes = new ProbeVolumes();
        int row = volumes.Add(1, Vector3.Zero, new Vector3(4, 2, 6), 1, 1, 1);

        Vector3 position = volumes.GetProbePosition(row, 0, 0, 0);

        position.Should().Be(Vector3.Zero);
    }

    [Theory]
    [InlineData(32, 32, 32, true)]
    [InlineData(33, 32, 32, false)]
    [InlineData(0, 1, 1, false)]
    [InlineData(1025, 1, 1, false)]
    [InlineData(70000, 70000, 1, false)]
    public void AVolumeHoldsSoManyProbesAndNoMore(int x, int y, int z, bool holds)
    {
        IrradianceProbes.Holds(x, y, z).Should().Be(holds);
    }
}
