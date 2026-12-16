using System;

using Straylight.Editor.Assets.Flows;

namespace Straylight.Editor.Assets.Tests.Flows;

/// <summary>Builds a flow document over Cellar.slflow in a temporary content folder.</summary>
internal sealed class FlowDocumentTestsBuilder : IDisposable
{
    public const string Cellar = "Cellar.slflow";

    private const string CellarText = """
        {
          // The cellar's quest.
          "nodes": [ { "id": "start", "type": "start" }, { "id": "end", "type": "end", "x": 200, "y": 40 }, ],
          "links": [ { "from": "start", "to": "end" } ]
        }
        """;

    private readonly UnsavedContentTestsBuilder _files = new UnsavedContentTestsBuilder();

    public FlowDocumentTestsBuilder()
    {
        _files.WithFile(Cellar, CellarText);
        Content = _files.Build();
    }

    public UnsavedContent Content { get; }

    public FlowDocument Build()
    {
        return new FlowDocument(Content, Cellar);
    }

    public string ReadFile()
    {
        return _files.ReadFile(Cellar);
    }

    public void WriteFile(string text)
    {
        _files.WithFile(Cellar, text);
    }

    public void Dispose()
    {
        _files.Dispose();
    }
}
