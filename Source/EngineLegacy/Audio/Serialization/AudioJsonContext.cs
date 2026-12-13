using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Scripting;
using FlickerVoid.EngineLegacy.Audio.Sounds;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Audio.Serialization;

/// <summary>Source-generated JSON for the audio components scenes hold and the sounds, effects and nodes data assets and flows hold.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UseStringEnumConverter = true,
    Converters = [typeof(Vector3JsonConverter), typeof(TagJsonConverter)])]
[JsonSerializable(typeof(AudioListener))]
[JsonSerializable(typeof(SoundEmitter))]
[JsonSerializable(typeof(RoomReverb))]
[JsonSerializable(typeof(SoundDefinition))]
[JsonSerializable(typeof(PlaySoundEffect))]
[JsonSerializable(typeof(PlaySoundNode))]
[JsonSerializable(typeof(MixSet))]
[JsonSerializable(typeof(MusicArrangement))]
[JsonSerializable(typeof(MusicArea))]
[JsonSerializable(typeof(SceneMusic))]
[JsonSerializable(typeof(MusicSaveState))]
[JsonSerializable(typeof(PlayMusicEffect))]
[JsonSerializable(typeof(PlayMusicNode))]
[JsonSerializable(typeof(PlayMusicShotEffect))]
[JsonSerializable(typeof(PlayMusicShotNode))]
[JsonSerializable(typeof(AskMusicEffect))]
[JsonSerializable(typeof(ReleaseMusicEffect))]
[JsonSerializable(typeof(AskMusicNode))]
public sealed partial class AudioJsonContext : JsonSerializerContext;
