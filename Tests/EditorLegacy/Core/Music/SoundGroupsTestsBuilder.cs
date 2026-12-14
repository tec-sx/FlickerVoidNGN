using System.Text;

using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EditorLegacy.Core.Tags;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>Builds the sound groups of a project whose Content is held in memory: its files by content path, its sounds and its tags.</summary>
internal sealed class SoundGroupsTestsBuilder
{
    public Dictionary<string, string> Files { get; } = [];

    public List<string> Sounds { get; } = [];

    public List<string> Arrangements { get; } = [];

    public TagCatalog Tags { get; } = new();

    public MusicArrangement Arrangement { get; } = new() { Tempo = 96 };

    /// <summary>A sound file of the project, in no group.</summary>
    public SoundGroupsTestsBuilder WithFile(string path)
    {
        Sounds.Add(path);
        return this;
    }

    /// <summary>A sound of the project as its JSON, listed with its files.</summary>
    public SoundGroupsTestsBuilder WithSound(string path, string json)
    {
        Sounds.Add(path);
        Files[path] = json;
        return this;
    }

    public SoundGroupsTestsBuilder WithGroups(params string[] names)
    {
        Tags.Load(names);
        return this;
    }

    /// <summary>Another arrangement of the project, as its JSON.</summary>
    public SoundGroupsTestsBuilder WithArrangement(string path, string json)
    {
        Files[path] = json;
        Arrangements.Add(path);
        return this;
    }

    /// <summary>The services over the project held here, for whatever else reads its sounds and arrangements.</summary>
    /// <summary>The services over the project's files, with a preview to play through when one is given.</summary>
    public MusicEditorServices Services(Func<MusicPreview?>? preview = null)
    {
        return new MusicEditorServices
        {
            Preview = preview,
            Sounds = () => Sounds,
            Cues = () => Arrangements,
            ReadFile = Read,
            WriteFile = Write,
            Tags = Tags,
        };
    }

    public SoundGroups Build() => new(Services());

    public byte[]? Read(string path) => Files.TryGetValue(path, out string? text) ? Encoding.UTF8.GetBytes(text) : null;

    public void Write(string path, byte[] bytes)
    {
        if (!Files.ContainsKey(path))
        {
            Sounds.Add(path);
        }

        Files[path] = Encoding.UTF8.GetString(bytes);
    }
}
