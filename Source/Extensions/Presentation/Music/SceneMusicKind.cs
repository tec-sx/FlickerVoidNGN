using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Presentation.Music;

/// <summary>
/// A scene's music in its file: <c>"sceneMusic": { "music": "Music/Street.slmusic", "ambience": "Music/StreetAmbience.slmusic" }</c>,
/// either left out. Each plays as play begins (in place of what played on its bus, on that one's bar); once no scene music is left
/// active, the music and the ambience stop on their bars. Not saved: the music's own section keeps what plays.
/// </summary>
internal sealed class SceneMusicKind : ComponentKind
{
    public const string Key = "sceneMusic";

    private readonly MusicPlayer _music;
    private readonly MusicLibrary _library;
    private readonly EntityMap _map = new EntityMap(4);
    private string[] _songs;
    private string[] _ambiences;
    private bool[] _active;

    public SceneMusicKind(MusicPlayer music, MusicLibrary library)
        : base(Key, 52)
    {
        SetFiles("music", new string[] { ".slmusic" });
        SetFiles("ambience", new string[] { ".slmusic" });
        SetDefaults("{ \"music\": \"\", \"ambience\": \"\" }");
        _music = music;
        _library = library;
        _songs = new string[_map.Capacity];
        _ambiences = new string[_map.Capacity];
        _active = new bool[_map.Capacity];
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its sceneMusic is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(row, this, context, i);

            Entity entity = entities[i];
            Remove(entity);
            int at = _map.Add(entity);
            if (at == _songs.Length)
            {
                Array.Resize(ref _songs, _songs.Length * 2);
                Array.Resize(ref _ambiences, _ambiences.Length * 2);
                Array.Resize(ref _active, _active.Length * 2);
            }

            _songs[at] = fields.Text("music"u8, "");
            _ambiences[at] = fields.Text("ambience"u8, "");
            _active[at] = false;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        int row = _map.GetRow(entity);
        writer.WriteStartObject();
        if (row >= 0 && _songs[row].Length > 0)
        {
            writer.WriteString("music", _songs[row]);
        }

        if (row >= 0 && _ambiences[row].Length > 0)
        {
            writer.WriteString("ambience", _ambiences[row]);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_map.Remove(entity, out row, out moved))
        {
            return;
        }

        if (_active[row])
        {
            _music.LeaveScene();
        }

        _songs[row] = _songs[moved];
        _ambiences[row] = _ambiences[moved];
        _active[row] = _active[moved];
        _songs[moved] = null!;
        _ambiences[moved] = null!;
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_map.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public override void Activate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int row = _map.GetRow(entities[i]);
            if (row < 0 || _active[row])
            {
                continue;
            }

            _active[row] = true;
            _music.EnterScene();
            Play(_songs[row]);
            Play(_ambiences[row]);
        }
    }

    public override void Deactivate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int row = _map.GetRow(entities[i]);
            if (row < 0 || !_active[row])
            {
                continue;
            }

            _active[row] = false;
            _music.LeaveScene();
        }
    }

    private void Play(string path)
    {
        if (path.Length == 0)
        {
            return;
        }

        MusicArrangement? arrangement = _library.Find(path);
        if (arrangement is not null)
        {
            _music.Play(arrangement);
        }
    }
}
