using FlickerVoid.Engine.Audio;
using FlickerVoid.Engine.Runtime.Loop;

namespace FlickerVoid.Editor.Core.Tests;

/// <summary>Adds sound and music to the editor's game, as Bleeders' gameplay module does.</summary>
internal sealed class AudioModule : IGameModule
{
    public void Add(Game game) => game.AddAudio();
}
