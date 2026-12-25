using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Upscaling;
using Straylight.Engine.Services.Configuration;

namespace Straylight.Engine.Graphics.Tests.Rendering;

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
            "r.LocalLights", "r.GpuLightClusters", "r.Probes", "r.RayTracing", "r.LiveProbes", "r.AntiAliasing", "r.ViewportAntiAliasing",
            "r.RayReconstruction", "r.DepthFades", "r.Water", "r.Parallax", "r.Decals", "r.Coats", "r.SkinWeights", "r.Anisotropy", "r.RayStructureBudget", "r.VSync",
            "r.MaxFps", "r.DebugView");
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
        settings.AntiAliasing.Text.Should().Be("DlssQuality");
        settings.ViewportAntiAliasing.Text.Should().Be("Cmaa2");
        settings.Parallax.Boolean.Should().BeTrue();
        settings.Decals.Boolean.Should().BeTrue();
        settings.SkinWeights.Integer.Should().Be(8);
        settings.Anisotropy.Integer.Should().Be(8);
        settings.RayStructureBudget.Integer.Should().Be(256);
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
        _builder.Configuration.Execute("r.AntiAliasing Dlaa");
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
        configuration.Execute("r.AntiAliasing Dlaa");
        configuration.Execute("r.RayReconstruction false");
        configuration.Execute("r.DepthFades false");
        configuration.Execute("r.Parallax false");
        configuration.Execute("r.Decals false");
        configuration.Execute("r.SkinWeights 2");
        configuration.Execute("r.Anisotropy 4");
        configuration.Execute("r.RayStructureBudget 64");
        configuration.Execute("r.DebugView Normal");

        settings.Apply(renderer);

        renderer.LocalLights.Should().BeFalse();
        renderer.GpuLightClusters.Should().BeFalse();
        renderer.Probes.Should().BeFalse();
        renderer.LiveProbes.Should().BeFalse();
        renderer.RayTracing.Should().BeTrue("r.RayTracing stayed on");
        renderer.AntiAliasing.Should().Be(AntiAliasing.Dlaa);
        renderer.RayReconstruction.Should().BeFalse();
        renderer.DepthFades.Should().BeFalse();
        renderer.Parallax.Should().BeFalse();
        renderer.Decals.Should().BeFalse();
        renderer.MaxSkinWeights.Should().Be(2);
        renderer.Anisotropy.Should().Be(4);
        renderer.RayStructureBudget.Should().Be(64);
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
    public void KeepsAnisotropyBetweenOneAndSixteenAndTheRayStructureBudgetFromNoneUp()
    {
        GraphicsSettings settings = _builder.Build();
        Renderer renderer = _builder.BuildRenderer();

        _builder.Configuration.Execute("r.Anisotropy 2");
        string many = _builder.Configuration.Execute("r.Anisotropy 32");
        string none = _builder.Configuration.Execute("r.Anisotropy 0");
        string less = _builder.Configuration.Execute("r.RayStructureBudget -1");
        string zero = _builder.Configuration.Execute("r.RayStructureBudget 0");
        settings.Apply(renderer);

        many.Should().Be("'32' is not from 1 to 16 for r.Anisotropy.");
        none.Should().Be("'0' is not from 1 to 16 for r.Anisotropy.");
        less.Should().Be("'-1' is not from 0 to 4096 for r.RayStructureBudget.");
        zero.Should().NotContain("is not from");
        renderer.Anisotropy.Should().Be(2);
        renderer.RayStructureBudget.Should().Be(0);
    }

    [Fact]
    public void GivesAViewportItsOwnAntiAliasing()
    {
        GraphicsSettings settings = _builder.Build();
        Renderer renderer = _builder.BuildRenderer();
        _builder.Configuration.Execute("r.AntiAliasing DlssQuality");
        _builder.Configuration.Execute("r.ViewportAntiAliasing Dlaa");

        settings.ApplyToViewport(renderer);

        renderer.AntiAliasing.Should().Be(AntiAliasing.Dlaa);
    }

    [Fact]
    public void ReadsAFileFromBeforeUpscalingBecameAntiAliasing()
    {
        GraphicsSettings settings = _builder.Build();
        ConfigurationManager configuration = _builder.Configuration;

        string[] problems = configuration.Apply("{ \"r.Upscaling\": \"Dlaa\", \"r.ViewportUpscaling\": \"Quality\" }");

        problems.Should().BeEmpty();
        settings.AntiAliasing.Text.Should().Be("Dlaa");
        settings.ViewportAntiAliasing.Text.Should().Be("DlssQuality");
        string written = configuration.Write();
        written.Should().Contain("r.AntiAliasing").And.NotContain("Upscaling", "the old names are read, never written");
    }

    [Fact]
    public void DeclaresTheAdapterToOpenAtTheNextStart()
    {
        GraphicsSettings settings = new GraphicsSettings(false);

        settings.Adapter.Name.Should().Be("r.Adapter");
        settings.Adapter.Text.Should().BeEmpty("the best GPU is opened unless one is named");
        settings.Adapter.Saved.Should().BeTrue();
    }
}
