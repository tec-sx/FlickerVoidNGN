using Straylight.Framework.Entities;

using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Editor.Assets;

namespace Straylight.Editor.Core.Setups.Live;

/// <summary>
/// The Character Tool's character as the setup editor's one live character while it plays the setup: the viewport plays it on
/// each frame, so <see cref="Play"/> leaves it be, and the level's animation reads it and holds its parameters and tags.
/// </summary>
public sealed class BodyLiveCharacters(EditorScene scene, CharacterStage stage, string name) : ILiveCharacters
{
    private readonly SceneLiveCharacters _scene = new(scene);

    public IReadOnlyList<LiveCharacter> Find(string setup)
    {
        if (!stage.TryGetRoot(out Entity body))
        {
            return [];
        }

        string played = scene.Game.Animation.Animators.GetSetupPath(body);
        if (!ContentManager.PathComparer.Equals(played, setup))
        {
            return [];
        }

        return [new LiveCharacter(name, body)];
    }

    public void Play(float seconds)
    {
    }

    public LiveFrame? Read(LiveCharacter character, float time) => _scene.Read(character, time, withPose: false);

    public void Mock(LiveCharacter character, string parameter, float value) => _scene.Mock(character, parameter, value);

    public void Unmock(LiveCharacter character, string parameter) => _scene.Unmock(character, parameter);

    public void MockTags(LiveCharacter character, IReadOnlyList<string> tags) => _scene.MockTags(character, tags);

    public void ClearMocks(LiveCharacter character) => _scene.ClearMocks(character);

    public void Inspect(LiveCharacter character, bool nodes, string? watched) => _scene.Inspect(character, nodes, watched);

    public LivePose? Sample(string played, string skeleton, float time) => _scene.Sample(played, skeleton, time);
}
