using FlickerVoid.EngineLegacy.Audio.Sounds;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>Plays a content sound once in the editor, as the asset browser does with the sound picked twice.</summary>
public interface ISoundPreview
{
    SoundHandle PlayOnce(string path);

    void Stop(SoundHandle handle);

    bool IsPlaying(SoundHandle handle);
}
