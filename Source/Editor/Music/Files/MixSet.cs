using System.Collections.Generic;

using Straylight.Engine.Managers.Sound;

namespace Straylight.Editor.Music.Files;

/// <summary>The mix states of a game, as the editor reads and writes <c>Audio/Mix.slmix</c>; a game without one has <see cref="Default"/>.</summary>
public sealed class MixSet
{
    /// <summary>The extension of mix files.</summary>
    public const string Extension = ".slmix";

    /// <summary>Where the game's mix is, in content.</summary>
    public const string Path = "Audio/Mix.slmix";

    public const string Indoors = "Mix.Indoors";

    public const string Paused = "Mix.Paused";

    public List<MixState> States { get; set; } = new List<MixState>();

    /// <summary>The states every game has: indoors dulls the ambience, and a pause lowers the music.</summary>
    public static MixSet Default()
    {
        MixSet mix = new MixSet();
        MixState indoors = new MixState();
        indoors.Name = Indoors;
        indoors.Fade = 0.3f;
        MixDuck ambience = new MixDuck();
        ambience.Bus = AudioBusType.Ambience;
        ambience.Gain = 0.6f;
        ambience.Cutoff = 1200;
        indoors.Ducks.Add(ambience);
        mix.States.Add(indoors);
        MixState paused = new MixState();
        paused.Name = Paused;
        paused.Fade = 0.2f;
        MixDuck music = new MixDuck();
        music.Bus = AudioBusType.Music;
        music.Gain = 0.7f;
        paused.Ducks.Add(music);
        mix.States.Add(paused);
        return mix;
    }
}
