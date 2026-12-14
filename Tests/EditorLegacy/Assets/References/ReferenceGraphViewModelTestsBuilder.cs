using FlickerVoid.EditorLegacy.Assets.References;

namespace FlickerVoid.EditorLegacy.Assets.Tests.References;

/// <summary>A project of the files given (as <see cref="ReferenceIndexTestsBuilder"/> makes it) and the references of one of its files.</summary>
internal sealed class ReferenceGraphViewModelTestsBuilder : IDisposable
{
    private readonly ReferenceIndexTestsBuilder _project = new();

    public ReferenceGraphViewModelTestsBuilder WithFile(string path, string contents)
    {
        _project.WithFile(path, contents);
        return this;
    }

    public ReferenceGraphViewModelTestsBuilder WithCode(string path, string contents)
    {
        _project.WithCode(path, contents);
        return this;
    }

    /// <summary>A scene whose signposts name the errands given.</summary>
    public ReferenceGraphViewModelTestsBuilder WithScene(string path, params string[] errands)
    {
        IEnumerable<string> entities = errands.Select((errand, index) => $$"""{ "name": "Sign {{index}}", "components": { "signpost": { "errand": "{{errand}}" } } }""");
        string json = $$"""{ "entities": [ {{string.Join(", ", entities)}} ] }""";
        _project.WithFile(path, json);
        return this;
    }

    /// <summary>An errand with the id, naming the scene and the next errand's id.</summary>
    public ReferenceGraphViewModelTestsBuilder WithErrand(string path, string id, string scene = "", string next = "")
    {
        _project.WithFile(path, $$"""{ "type": "errand", "id": "{{id}}", "scene": "{{scene}}", "next": "{{next}}" }""");
        return this;
    }

    public ReferenceGraphViewModel Build(string focus)
    {
        ReferenceIndex index = _project.Build();
        return new ReferenceGraphViewModel(index, focus);
    }

    public void Dispose() => _project.Dispose();
}
