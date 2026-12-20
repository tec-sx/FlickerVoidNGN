using System;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Upscaling;
using Straylight.Engine.Services.Configuration;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class GraphicsSettingsTests : IDisposable
{
    private readonly GraphicsSettingsTestsBuilder _builder = new GraphicsSettingsTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void RegistersTheRendererVariablesForSettingsFilesToKeep()
    {
        GraphicsSettings settings = _builder.Build();

        string[] names = new string[settings.Variables.Length];
        for (int index = 0; index < names.Length; index++)
        {
            names[index] = settings.Variables[index].Name;
        }

        names.Should().Equal(
            "r.LocalLights", "r.GpuLightClusters", "r.Probes", "r.RayTracing", "r.LiveProbes", "r.Upscaling", "r.ViewportUpscaling",
            "r.RayReconstruction", "r.DepthFades", "r.SkinWeights", "r.VSync", "r.DebugView");
        _builder.Configuration.FindVariable("r.RayTracing").Should().BeSameAs(settings.RayTracing);
        settings.DebugView.Saved.Should().BeFalse("a debug view is for the session it was turned on in");
        settings.VSync.Saved.Should().BeTrue();
    }

    [Fact]
    public void StartsWhereANewRendererStands()
    {
        GraphicsSettings settings = _builder.Build();

        settings.LocalLights.Boolean.Should().BeTrue();
        settings.RayTracing.Boolean.Should().BeTrue();
        settings.Upscaling.Text.Should().Be("Quality");
        settings.ViewportUpscaling.Text.Should().Be("Off");
        settings.SkinWeights.Integer.Should().Be(8);
        settings.VSync.Boolean.Should().BeFalse("the program gave false");
        settings.DebugView.Text.Should().Be("Lit");
    }

    [Fact]
    public void SaysWhenAnyVariableChanges()
    {
        GraphicsSettings settings = _builder.Build();
        int changes = 0;
        settings.Changed += () => changes++;

        _builder.Configuration.Execute("r.Probes false");
        _builder.Configuration.Execute("r.Upscaling Dlaa");
        _builder.Configuration.Execute("r.SkinWeights 4");

        changes.Should().Be(3);
    }

    [Fact]
    public void SetsARendererAsTheVariablesSay()
    {
        GraphicsSettings settings = _builder.Build();
        Renderer renderer = _builder.BuildRenderer();
        ConfigurationManager configuration = _builder.Configuration;
        configuration.Execute("r.LocalLights false");
        configuration.Execute("r.GpuLightClusters false");
        configuration.Execute("r.Probes false");
        configuration.Execute("r.LiveProbes false");
        configuration.Execute("r.Upscaling Dlaa");
        configuration.Execute("r.RayReconstruction false");
        configuration.Execute("r.DepthFades false");
        configuration.Execute("r.SkinWeights 2");
        configuration.Execute("r.DebugView Normal");

        settings.Apply(renderer);

        renderer.LocalLights.Should().BeFalse();
        renderer.GpuLightClusters.Should().BeFalse();
        renderer.Probes.Should().BeFalse();
        renderer.LiveProbes.Should().BeFalse();
        renderer.RayTracing.Should().BeTrue("r.RayTracing stayed on");
        renderer.Upscaling.Should().Be(UpscaleMode.Dlaa);
        renderer.RayReconstruction.Should().BeFalse();
        renderer.DepthFades.Should().BeFalse();
        renderer.MaxSkinWeights.Should().Be(2);
        renderer.DebugView.Should().Be(DebugView.Normal);
    }

    [Fact]
    public void KeepsSkinWeightsBetweenOneAndTheMost()
    {
        GraphicsSettings settings = _builder.Build();
        Renderer renderer = _builder.BuildRenderer();

        _builder.Configuration.Execute("r.SkinWeights 2");
        string many = _builder.Configuration.Execute("r.SkinWeights 20");
        string none = _builder.Configuration.Execute("r.SkinWeights 0");
        settings.Apply(renderer);

        many.Should().Be("'20' is not from 1 to 8 for r.SkinWeights.");
        none.Should().Be("'0' is not from 1 to 8 for r.SkinWeights.");
        renderer.MaxSkinWeights.Should().Be(2);
    }

    [Fact]
    public void GivesAViewportItsOwnUpscaling()
    {
        GraphicsSettings settings = _builder.Build();
        Renderer renderer = _builder.BuildRenderer();
        _builder.Configuration.Execute("r.Upscaling Quality");
        _builder.Configuration.Execute("r.ViewportUpscaling Dlaa");

        settings.ApplyToViewport(renderer);

        renderer.Upscaling.Should().Be(UpscaleMode.Dlaa);
    }
}
