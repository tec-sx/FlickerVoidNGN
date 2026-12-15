using System;
using Straylight.Framework;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music;

/// <summary>
/// The music's frame, after the frame's end and before Audio, so a scene a travel brought plays from that frame: the music areas
/// entered and left are asked and released (only while simulating, as physics tells them only then), and the player decides the
/// bars ahead. It runs while editing and while paused, so music plays under a menu and in the editor.
/// </summary>
internal sealed class MusicSystem : GameSystem
{
    private readonly Game _game;
    private readonly MusicPlayer _player;
    private readonly TriggerTable _triggers;
    private readonly TagRegistry _tags;
    private readonly Tag _areaKind;

    public MusicSystem(Game game, MusicPlayer player, Tag areaKind)
        : base("Music")
    {
        _game = game;
        _player = player;
        _triggers = game.Physics.Triggers;
        _tags = game.Tags;
        _areaKind = areaKind;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        bool simulating = _game.IsPlaying && !_game.Pauses.IsPaused;
        if (simulating)
        {
            HearAreas();
        }

        _player.Update(time.UnscaledSeconds, simulating);
    }

    private void HearAreas()
    {
        ReadOnlySpan<TriggerEvent> entered = _triggers.Entered;
        for (int i = 0; i < entered.Length; i++)
        {
            Tag kind = entered[i].Kind;
            if (kind != _areaKind && _tags.IsA(kind, _areaKind))
            {
                _player.AskArea(kind);
            }
        }

        ReadOnlySpan<TriggerEvent> left = _triggers.Left;
        for (int i = 0; i < left.Length; i++)
        {
            Tag kind = left[i].Kind;
            if (kind != _areaKind && _tags.IsA(kind, _areaKind))
            {
                _player.ReleaseArea(kind);
            }
        }
    }
}
