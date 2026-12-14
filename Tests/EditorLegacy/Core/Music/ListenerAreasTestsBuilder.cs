using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Sounds;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>Builds a world of music areas, each a box of 8 by 3 by 8 metres standing on the ground, and a listener placed in it.</summary>
internal sealed class ListenerAreasTestsBuilder : IDisposable
{
    public World World { get; } = World.Create();

    public Entity WithArea(string name, Vector3 position, params string[] asks)
    {
        Transform transform = new() { Position = position };
        TriggerArea area = new() { Size = new Vector3(8, 3, 8), Offset = new Vector3(0, 1.5f, 0) };
        MusicArea music = new() { Asks = [.. asks.Select(ask => new Tag(ask))] };
        return World.Create(transform, area, music, new EntityName(name));
    }

    public Entity WithListener(Vector3 position)
    {
        Transform transform = new() { Position = position };
        return World.Create(transform, new AudioListener(), new EntityName("Fox"));
    }

    public void Dispose() => World.Dispose();
}
