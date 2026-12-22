using System.IO;
using Straylight.Engine.Managers.Sound;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Cues;
using Straylight.Extensions.Presentation.Music.Effects;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Presentation.Music;

/// <summary>
/// Layered music and ambience on a grid of bars, as a Framework extension a game lists among its modules: arrangements read from
/// <c>.slmusic</c> files, a stack of them a bus, cues chosen by what is asked, fills, markers, shots and scatters; a scene's music
/// (<c>sceneMusic</c>); music areas, the physics areas under <c>Music</c>; the effects askMusic, releaseMusic, playMusic and
/// playMusicShot; and its share of a save. It plays on Audio's buses through the Engine's Sound Manager. A game without sound reads
/// the same scenes and scripts, and nothing plays. Pattern: Plugin.
/// </summary>
public sealed class MusicExtension : GameModule
{
    /// <summary>Mixed into the game's seed, so the music's random is its own and the same for the same seed.</summary>
    private const ulong SeedMix = 0xD1B54A32D192ED03UL;

    private MusicPlayer? _player;
    private MusicLibrary? _library;
    private MusicSystem? _system;
    private Tag _areaKind;

    public override string Name
    {
        get
        {
            return "Music";
        }
    }

    /// <summary>What plays the music; null in a game without sound.</summary>
    public MusicPlayer? Player
    {
        get
        {
            return _player;
        }
    }

    /// <summary>The arrangements read; null in a game without sound.</summary>
    public MusicLibrary? Library
    {
        get
        {
            return _library;
        }
    }

    /// <summary>The kind under which physics areas are music areas: while someone is in one, its kind is asked of the music.</summary>
    public Tag AreaKind
    {
        get
        {
            return _areaKind;
        }
    }

    public override void Load(Game game)
    {
        _areaKind = game.Tags.Declare("Music");
        AudioManager? audio = game.Audio;
        SoundManager? sound = game.Engine.Sound;
        if (audio is null || sound is null)
        {
            game.Components.LeaveOut(SceneMusicKind.Key);
            RegisterEffects(null, null, game.Rules, game.Tags);
            return;
        }

        _library = new MusicLibrary(game.Engine.Resources, game.Tags, game.Rules, game.Engine.Log.Category("Music"));
        ulong seed = game.Random.Seed ^ SeedMix;
        _player = new MusicPlayer(audio, sound, _library, game.Tags, game.Facts, game.EntityTags, game.Entities, game.Clock, seed);
        game.Components.Register(new SceneMusicKind(_player, _library));
        RegisterEffects(_player, _library, game.Rules, game.Tags);
        game.Saves.Register(new MusicSection(_player));
        _system = new MusicSystem(game, _player, _areaKind);
        game.Frame.Add(FramePhaseType.Settled, _system);
    }

    /// <summary>What each bus plays, and the music's voices and clips.</summary>
    public override void Tell(Game game, DebugText line)
    {
        if (_player is null)
        {
            return;
        }

        TellBus(line, "  music: ", _player.GetCurrent(AudioBusType.Music));
        TellBus(line, "  ambience: ", _player.GetCurrent(AudioBusType.Ambience));
        MusicStatistics statistics = new MusicStatistics();
        _player.GetStatistics(ref statistics);
        line.Add("  voices ").Add(statistics.Voices).Add(", arrangements ").Add(statistics.Arrangements).Add(", stretched clips kept ").Add(statistics.StretchedClips).End();
        line.Add("  sent ahead ").Add(statistics.Lookahead * 1000.0 / AudioFormat.SampleRate, "0").Add(" ms").End();
    }

    private static void TellBus(DebugText line, string bus, MusicArrangement? arrangement)
    {
        if (arrangement is not null)
        {
            line.Add(bus).Add(arrangement.Path).End();
        }
    }

    public override bool Check(Game game, string path)
    {
        if (_library is null || Path.GetExtension(path) != MusicArrangement.Extension)
        {
            return false;
        }

        _library.Find(path);
        return true;
    }

    /// <summary>The music leaves the frame, every voice it plays stops at once, and the library lets go of its files.</summary>
    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }

        if (_player is not null)
        {
            _player.StopAll();
        }

        if (_library is not null)
        {
            _library.Dispose();
        }
    }

    private static void RegisterEffects(MusicPlayer? player, MusicLibrary? library, RuleTypes rules, TagRegistry tags)
    {
        EffectReader reader = new EffectReader(player, library, tags);
        rules.RegisterEffect(AskMusicEffect.AskName, reader.ReadAsk);
        rules.RegisterEffect(AskMusicEffect.ReleaseName, reader.ReadRelease);
        rules.RegisterEffect(PlayMusicEffect.Name, reader.ReadPlayMusic);
        rules.RegisterEffect(PlayMusicShotEffect.Name, reader.ReadPlayShot);
    }

    /// <summary>Reads the music's effects for the rules, made with the player or with none for a game without sound.</summary>
    private sealed class EffectReader
    {
        private readonly MusicPlayer? _player;
        private readonly MusicLibrary? _library;
        private readonly TagRegistry _tags;

        public EffectReader(MusicPlayer? player, MusicLibrary? library, TagRegistry tags)
        {
            _player = player;
            _library = library;
            _tags = tags;
        }

        public AskMusicEffect ReadAsk(FieldReader fields)
        {
            return AskMusicEffect.Read(_player, _tags, fields, false);
        }

        public AskMusicEffect ReadRelease(FieldReader fields)
        {
            return AskMusicEffect.Read(_player, _tags, fields, true);
        }

        public PlayMusicEffect ReadPlayMusic(FieldReader fields)
        {
            return PlayMusicEffect.Read(_player, _library, fields);
        }

        public PlayMusicShotEffect ReadPlayShot(FieldReader fields)
        {
            return PlayMusicShotEffect.Read(_player, _tags, fields);
        }
    }
}
