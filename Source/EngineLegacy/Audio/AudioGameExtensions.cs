using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Scripting;
using FlickerVoid.EngineLegacy.Audio.Serialization;
using FlickerVoid.EngineLegacy.Audio.Sounds;
using FlickerVoid.EngineLegacy.Audio.Spatial;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Audio;

/// <summary>
/// Adds sound to a game: the <c>audioListener</c> and <c>soundEmitter</c> components, the <c>sound</c> data asset type, the
/// <c>playSound</c> effect and flow node, the <c>audio.</c> volumes on the console, and the audio system (a frame system and the
/// <see cref="IAudioEngine"/> service), whose mixer a host's device plays; without a device nothing is heard and everything else
/// works. And layered music and ambience: the <c>music</c> data asset type, the <c>musicArea</c> and <c>sceneMusic</c> components,
/// the <c>playMusic</c>, <c>playMusicShot</c> and <c>askMusic</c> effects and flow nodes (and the <c>releaseMusic</c> effect), and the music system (a frame system and the
/// <see cref="IMusicPlayer"/> service); music areas need the cameras' trigger areas (<c>AddCameras</c>).
/// </summary>
public static class AudioGameExtensions
{
    public static AudioSystem AddAudio(this Game game)
    {
        game.Spawner.Register("audioListener", AudioJsonContext.Default.AudioListener);
        game.Spawner.Register("soundEmitter", AudioJsonContext.Default.SoundEmitter);
        game.Spawner.Register("roomReverb", AudioJsonContext.Default.RoomReverb);
        game.Data.AddResolver(AudioJsonContext.Default);
        game.Data.Register<SoundDefinition>("sound", SoundDefinition.Extension);
        game.Data.Register<MixSet>("mix", MixSet.Extension);
        game.Data.RegisterDerived<Effect, PlaySoundEffect>("playSound");
        game.Data.RegisterDerived<FlowNode, PlaySoundNode>("playSound");
        AudioSystem audio = new(game) { SteamAudio = SteamAudio.TryCreate() };
        audio.Settings.Register(game.DebugConsole);
        game.FrameSystems.Add(audio);
        game.Services.AddService(audio);
        game.Services.AddService<IAudioEngine>(audio);
        game.Spawner.Register("musicArea", AudioJsonContext.Default.MusicArea);
        game.Spawner.Register("sceneMusic", AudioJsonContext.Default.SceneMusic);
        game.Data.Register<MusicArrangement>("music", MusicArrangement.Extension);
        game.Data.RegisterDerived<Effect, PlayMusicEffect>("playMusic");
        game.Data.RegisterDerived<FlowNode, PlayMusicNode>("playMusic");
        game.Data.RegisterDerived<Effect, PlayMusicShotEffect>("playMusicShot");
        game.Data.RegisterDerived<FlowNode, PlayMusicShotNode>("playMusicShot");
        game.Data.RegisterDerived<Effect, AskMusicEffect>("askMusic");
        game.Data.RegisterDerived<Effect, ReleaseMusicEffect>("releaseMusic");
        game.Data.RegisterDerived<FlowNode, AskMusicNode>("askMusic");
        MusicSystem music = new(game, audio);
        game.FrameSystems.Add(music);
        game.Services.AddService(music);
        game.Services.AddService<IMusicPlayer>(music);
        return audio;
    }
}
