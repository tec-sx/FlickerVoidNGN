using System;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;

namespace Straylight.Framework.Gameplay.Animation.Tests.Actors;

/// <summary>Actor files over files held in memory by their path, as JSON written by hand, read through the Resource Manager.</summary>
internal sealed class ActorFilesTestsBuilder : IDisposable
{
    private readonly AnimationManagerTestsBuilder _manager = new AnimationManagerTestsBuilder();

    public ActorFilesTestsBuilder WithFile(string path, string json)
    {
        _manager.WithFile(path, json);
        return this;
    }

    public ActorFiles Build()
    {
        return new ActorFiles(_manager.Resources);
    }

    public void Dispose()
    {
        _manager.Dispose();
    }
}
