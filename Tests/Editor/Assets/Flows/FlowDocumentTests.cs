using System;
using System.IO;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets.Flows;

namespace Straylight.Editor.Assets.Tests.Flows;

public sealed class FlowDocumentTests : IDisposable
{
    private readonly FlowDocumentTestsBuilder _builder = new FlowDocumentTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsTheFileWithItsCommentsAndTrailingCommas()
    {
        FlowDocument document = _builder.Build();

        JsonArray nodes = document.File["nodes"]!.AsArray();
        nodes.Should().HaveCount(2);
        nodes[1]!["x"]!.GetValue<double>().Should().Be(200);
    }

    [Fact]
    public void HoldsEditsUnsavedUntilTheyAreSaved()
    {
        FlowDocument document = _builder.Build();

        document.File["nodes"]![1]!["x"] = 320;
        document.Hold();

        _builder.Content.IsUnsaved(FlowDocumentTestsBuilder.Cellar).Should().BeTrue();
        _builder.ReadFile().Should().Contain("200");
        _builder.Content.Save(FlowDocumentTestsBuilder.Cellar);
        string saved = _builder.ReadFile();
        saved.Should().Contain("\"x\": 320").And.Contain("\"type\": \"end\"");
    }

    [Fact]
    public void OpensWithTheUnsavedEdits()
    {
        FlowDocument first = _builder.Build();
        first.File["nodes"]!.AsArray().RemoveAt(1);
        first.Hold();

        FlowDocument again = _builder.Build();

        again.File["nodes"]!.AsArray().Should().ContainSingle();
    }

    [Fact]
    public void RefusesAFileThatHoldsNoGraph()
    {
        _builder.WriteFile("[ 1, 2 ]");

        Action open = OpenCellar;

        open.Should().Throw<InvalidDataException>();
    }

    private void OpenCellar()
    {
        _builder.Build();
    }
}
