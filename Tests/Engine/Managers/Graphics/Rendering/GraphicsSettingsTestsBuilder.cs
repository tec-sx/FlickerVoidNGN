using System;

using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

/// <summary>Builds the r. variables registered with a configuration of their own, and a renderer to apply them to.</summary>
internal sealed class GraphicsSettingsTestsBuilder : IDisposable
{
    private readonly RendererTestsBuilder _renderer = new RendererTestsBuilder();

    public ConfigurationManager Configuration { get; } = new ConfigurationManager(new Log(new LogOptions()).Category("Configuration"));

    public GraphicsSettings Build()
    {
        GraphicsSettings settings = new GraphicsSettings(false);
        settings.Register(Configuration);
        return settings;
    }

    /// <summary>A renderer of a graphics manager on whatever GPU there is, skipping the test without one.</summary>
    public Renderer BuildRenderer()
    {
        return _renderer.Build();
    }

    public void Dispose()
    {
        _renderer.Dispose();
    }
}
