using System;
using Straylight.Framework.Gameplay.Animation.Characters;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;

namespace Straylight.Framework.Gameplay.Animation.Tests.Characters;

/// <summary>Character files over files held in memory by their path, as JSON written by hand, read through the Resource Manager.</summary>
internal sealed class CharacterFilesTestsBuilder : IDisposable
{
    private readonly AnimationManagerTestsBuilder _manager = new AnimationManagerTestsBuilder();

    public CharacterFilesTestsBuilder WithFile(string path, string json)
    {
        _manager.WithFile(path, json);
        return this;
    }

    public CharacterFiles Build()
    {
        return new CharacterFiles(_manager.Resources);
    }

    public void Dispose()
    {
        _manager.Dispose();
    }
}
