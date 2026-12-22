using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework;
using Straylight.Framework.Gameplay.Physics.Triggers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music;

/// <summary>
/// The music's frame, after the frame's end and before Audio, so a scene a travel brought plays from that frame: the music areas
/// with someone inside are asked, again when who is inside changed, and the player decides the bars ahead. It runs while editing and
/// while paused, so music plays under a menu and in the editor.
/// </summary>
internal sealed class MusicSystem : GameSystem
{
    private readonly Game _game;
    private readonly MusicPlayer _player;
    private readonly TriggerTable _triggers;
    private readonly TagRegistry _tags;
    private readonly Tag _areaKind;
    private long _seen;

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
        if (_triggers.IsKnown && _triggers.Changes != _seen)
        {
            _seen = _triggers.Changes;
            AskAreas();
        }

        bool simulating = _game.IsPlaying && !_game.Pauses.IsPaused;
        _player.Update(time.UnscaledSeconds, simulating);
    }

    private void AskAreas()
    {
        _player.ForgetAreas();
        int slots = _triggers.MemberSlots;
        for (int slot = 0; slot < slots; slot++)
        {
            TriggerEvent member;
            if (_triggers.TryGetMember(slot, out member) && member.Kind != _areaKind && _tags.IsA(member.Kind, _areaKind))
            {
                _player.AskArea(member.Kind);
            }
        }
    }
}
