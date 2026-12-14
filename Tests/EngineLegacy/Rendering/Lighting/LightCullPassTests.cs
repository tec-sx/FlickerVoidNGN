using FlickerVoid.EngineLegacy.Rendering.Lighting;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Lighting;

public sealed class LightCullPassTests : IDisposable
{
    private readonly LightCullPassTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Theory]
    [InlineData("Orthographic")]
    [InlineData("Perspective")]
    public void ListsTheSameLightsAsTheCpuClusterByCluster(string projection)
    {
        _builder.WithCamera(projection).WithScatteredLights(200).Render();

        _builder.CulledOnGpu.Should().BeTrue();
        for (int cluster = 0; cluster < LightClusters.Count; cluster++)
        {
            _builder.GpuLights(cluster).Should().Equal(_builder.CpuLights(cluster), "cluster {0} holds the same lights in the same order", cluster);
        }
    }

    [Fact]
    public void WritesEmptyRangesWithoutLights()
    {
        _builder.WithCamera("Perspective").Render();

        _builder.GpuRanges.Should().HaveCount(LightClusters.Count).And.OnlyContain(static range => range.Count == 0);
    }

    [Fact]
    public void KeepsTheFirstLightsOfAClusterReachedByMoreThanItHolds()
    {
        _builder.WithCamera("Perspective").WithStackedLights(LightCullPass.MaxClusterLights + 20).Render();

        uint[] expected = [.. Enumerable.Range(0, LightCullPass.MaxClusterLights).Select(static light => (uint)light)];
        _builder.GpuLights(0).Should().Equal(expected);
    }

    [Fact]
    public void LightsTheSameOnTheGpuAsOnTheCpu()
    {
        uint[] gpu = _builder.WithCamera("Perspective").WithScatteredLights(60).Render();
        using LightCullPassTestsBuilder cpuBuilder = new();
        uint[] cpu = cpuBuilder.WithCamera("Perspective").WithScatteredLights(60).OnCpu().Render();

        cpuBuilder.CulledOnGpu.Should().BeFalse();
        gpu.Should().Equal(cpu);
    }
}
