using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Extensions.Presentation.Music.Playing;

using Straylight.Editor.Music.Files;
using Straylight.Engine.Managers.Sound;
using Straylight.Extensions.Presentation.Music;
using Straylight.Framework;
using Straylight.Framework.Presentation.Audio.Tempo;
using Straylight.Framework.Rules;

using EditorArrangement = Straylight.Editor.Music.Files.MusicArrangement;
using EditorStackEntry = Straylight.Editor.Music.Files.MusicStackEntry;
using EditorTag = Straylight.Editor.Music.Files.Tag;
using FrameworkGame = Straylight.Framework.Game;
using GameArrangement = Straylight.Extensions.Presentation.Music.Arrangement.MusicArrangement;
using GameStackEntry = Straylight.Extensions.Presentation.Music.Playing.MusicStackEntry;
using GameTag = Straylight.Framework.Rules.Tag;

namespace Straylight.Editor.Core.Music;

/// <summary>The preview's music player as the music editor asks it things: by the names of cues, layers, shots and files.</summary>
public sealed class MusicPreviewPlayer
{
    private const int StackRoom = 16;

    private readonly MusicPreview _preview;
    private readonly FrameworkGame _game;
    private readonly MusicPlayer _player;
    private readonly MusicLibrary _library;
    private readonly GameStackEntry[] _stack = new GameStackEntry[StackRoom];
    private readonly List<string> _problems = new List<string>();

    public MusicPreviewPlayer(MusicPreview preview, FrameworkGame game, MusicExtension extension)
    {
        _preview = preview;
        _game = game;
        _player = extension.Player!;
        _library = extension.Library!;
    }

    public MusicPlayer Player
    {
        get { return _player; }
    }

    /// <summary>Whether every layer plays whatever its conditions say, as while a cue is edited.</summary>
    public bool IgnoreConditions
    {
        get { return _player.IgnoreConditions; }
        set { _player.IgnoreConditions = value; }
    }

    /// <summary>What went wrong reading the edited arrangement last, empty when it was read.</summary>
    public string Problem { get; private set; } = string.Empty;

    public void StopNow(AudioBusType bus)
    {
        _player.StopNow(bus);
    }

    /// <summary>Asks for a cue by name, or for none, so the arrangement goes where it would by itself.</summary>
    public void PickCue(string? cue, AudioBusType bus)
    {
        GameTag tag = GameTag.None;
        if (cue is not null)
        {
            _preview.TryDeclare(cue, out tag);
        }

        _player.SetCue(tag, bus);
    }

    public void Ask(EditorTag tag)
    {
        GameTag asked;
        if (_preview.TryDeclare(tag.Name, out asked))
        {
            _player.Ask(asked);
        }
    }

    public void Release(EditorTag tag)
    {
        GameTag asked;
        if (_preview.TryDeclare(tag.Name, out asked))
        {
            _player.Release(asked);
        }
    }

    public void PlayShot(string shot)
    {
        GameTag tag;
        if (_preview.TryDeclare(shot, out tag))
        {
            _player.Trigger(tag);
        }
    }

    /// <summary>Pushes a music file of the project over its bus's music.</summary>
    public void Push(string path)
    {
        GameArrangement? arrangement = _library.Find(path);
        if (arrangement is not null)
        {
            _player.Push(arrangement);
        }
    }

    public void Pop(AudioBusType bus)
    {
        _player.Pop(bus);
    }

    /// <summary>Plays the arrangement as the editor holds it, saved or not, from a bar counted from 1.</summary>
    public void Preview(string path, EditorArrangement arrangement, double bar = 1)
    {
        GameArrangement? read = Read(path, arrangement);
        if (read is not null)
        {
            _player.Preview(read, bar);
        }
    }

    public void Seek(double bar, AudioBusType bus)
    {
        _player.Seek(bar, bus);
    }

    /// <summary>The bus's stack, the bottom first, by the paths of the arrangements.</summary>
    public IReadOnlyList<EditorStackEntry> GetStack(AudioBusType bus)
    {
        int count = _player.GetStack(bus, _stack);
        EditorStackEntry[] entries = new EditorStackEntry[count];
        for (int i = 0; i < count; i++)
        {
            GameStackEntry entry = _stack[i];
            entries[i] = new EditorStackEntry(entry.Arrangement.Path, entry.IsHeld, entry.Bar, entry.Layers);
        }

        return entries;
    }

    public string? GetCue(AudioBusType bus)
    {
        GameTag cue = _player.GetCue(bus);
        return NameOf(cue);
    }

    public string? GetQueuedCue(AudioBusType bus)
    {
        GameTag cue = _player.GetQueuedCue(bus);
        return NameOf(cue);
    }

    public double GetBarsToChange(AudioBusType bus)
    {
        return _player.GetBarsToChange(bus);
    }

    public bool IsLayerOn(string layer, AudioBusType bus = AudioBusType.Music)
    {
        return _player.IsLayerOn(layer, bus);
    }

    public MusicPosition GetPosition(AudioBusType bus)
    {
        BarPosition position = _player.GetPosition(bus);
        return new MusicPosition(position.Bar, position.Beat, position.Bars);
    }

    public long GetFrameOfBar(double bar, AudioBusType bus)
    {
        return _player.GetFrameOfBar(bar, bus);
    }

    public void SetLayerMuted(string layer, bool muted)
    {
        _player.SetLayerMuted(layer, muted);
    }

    public void SetLayerSoloed(string layer, bool soloed)
    {
        _player.SetLayerSoloed(layer, soloed);
    }

    public void SetLayerGain(string layer, float gain)
    {
        _player.SetLayerGain(layer, gain);
    }

    public float GetLayerLevel(string layer, AudioBusType bus, SoundMeters meters)
    {
        return _player.GetLayerLevel(layer, bus, meters);
    }

    public float GetShotLevel(string shot, AudioBusType bus, SoundMeters meters)
    {
        GameTag tag;
        if (!_game.Tags.TryGet(shot, out tag))
        {
            return 0;
        }

        return _player.GetShotLevel(tag, bus, meters);
    }

    private string? NameOf(GameTag tag)
    {
        if (tag.IsNone)
        {
            return null;
        }

        return _game.Tags.GetName(tag);
    }

    /// <summary>The editor's arrangement as the game reads it: written as its file, then read by the Music extension's reader.</summary>
    private GameArrangement? Read(string path, EditorArrangement arrangement)
    {
        byte[] bytes = MusicFiles.Write(arrangement);
        _problems.Clear();
        try
        {
            using (JsonDocument document = JsonDocument.Parse(bytes))
            {
                GameArrangement read = MusicReading.Read(document.RootElement, path, _game.Tags, _game.Rules, _problems);
                Problem = string.Empty;
                if (_problems.Count > 0)
                {
                    Problem = _problems[0];
                }

                return read;
            }
        }
        catch (JsonException exception)
        {
            Problem = exception.Message;
            return null;
        }
        catch (ArgumentException exception)
        {
            Problem = exception.Message;
            return null;
        }
        catch (InvalidOperationException exception)
        {
            Problem = exception.Message;
            return null;
        }
    }
}
