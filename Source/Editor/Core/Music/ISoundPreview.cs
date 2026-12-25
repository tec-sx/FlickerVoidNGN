namespace Straylight.Editor.Core.Music;

/// <summary>Plays a content sound once in the editor, as the asset browser does with the sound picked twice; a sound is named by a number above 0.</summary>
public interface ISoundPreview
{
    int PlayOnce(string path);

    void Stop(int sound);

    bool IsPlaying(int sound);
}
