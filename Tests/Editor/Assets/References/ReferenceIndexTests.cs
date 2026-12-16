using System.Text;

using Straylight.Editor.Assets.References;

namespace Straylight.Editor.Assets.Tests.References;

public sealed class ReferenceIndexTests : IDisposable
{
    private readonly ReferenceIndexTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void LinksAFileToWhatItNamesAndBackWithWhereItIsNamed()
    {
        _builder
            .WithFile("Scenes/Town.slscene", """{ "entities": [ { "name": "Sign", "signpost": { "errand": "Errands/Sweep.sldata" } } ] }""")
            .WithFile("Errands/Sweep.sldata", """{ "type": "errand", "id": "Errand.Sweep", "scene": "Scenes/Town.slscene" }""");

        ReferenceIndex index = _builder.Build();

        index.GetUses("Scenes/Town.slscene").Should().Equal(
            new ContentLink("Scenes/Town.slscene", "Errands/Sweep.sldata", "Sign › signpost › errand", ContentLinkKind.Path));
        index.GetUsers("Scenes/Town.slscene").Should().Equal(
            new ContentLink("Errands/Sweep.sldata", "Scenes/Town.slscene", "scene", ContentLinkKind.Path));
        index.GetId("Errands/Sweep.sldata").Should().Be("Errand.Sweep");
    }

    [Fact]
    public void LinksTheProjectFileToTheContentItNames()
    {
        _builder
            .WithProject("Town.slproject", """{ "game": "Source/Town.csproj", "startupScene": "Scenes/Town.slscene", "splash": "Splash.jpg" }""")
            .WithFile("Scenes/Town.slscene", """{ "entities": [] }""");

        ReferenceIndex index = _builder.Build();

        index.GetUsers("Scenes/Town.slscene").Should().Equal(
            new ContentLink("Town.slproject", "Scenes/Town.slscene", "startupScene", ContentLinkKind.Path));
        index.Exists("Town.slproject").Should().BeTrue();
        index.GetFullPath("Town.slproject").Should().Be(Path.Combine(Path.GetDirectoryName(_builder.ContentFolder)!, "Town.slproject"));
    }

    [Fact]
    public void LinksATagToTheDataAssetWhoseIdItIs()
    {
        _builder
            .WithFile("Scenes/Town.slscene", """{ "entities": [ { "name": "Sign", "signpost": { "quest": "Errand.Dust" } } ] }""")
            .WithFile("Errands/Sweep.sldata", """{ "type": "errand", "id": "Errand.Sweep", "next": "Errand.Dust" }""")
            .WithFile("Errands/Dust.sldata", """{ "type": "errand", "id": "Errand.Dust", "next": "Key.Cellar" }""");

        ReferenceIndex index = _builder.Build();

        index.GetUsers("Errands/Dust.sldata").Should().BeEquivalentTo([
            new ContentLink("Scenes/Town.slscene", "Errands/Dust.sldata", "Sign › signpost › quest", ContentLinkKind.Id),
            new ContentLink("Errands/Sweep.sldata", "Errands/Dust.sldata", "next", ContentLinkKind.Id)]);
        index.GetUses("Errands/Dust.sldata").Should().BeEmpty();
    }

    [Fact]
    public void LinksCodeToTheContentPathsItWritesAndModelsToTheFilesBesideThem()
    {
        _builder
            .WithFile("Scenes/Main.slscene", """{ "entities": [] }""")
            .WithFile("Props/Crate.gltf", """{ "images": [ { "uri": "Wood.png" } ] }""")
            .WithFile("Props/Wood.png", "")
            .WithCode("Flow/GameFlow.cs", "class GameFlow { const string First = \"Scenes/Main.slscene\"; }");

        ReferenceIndex index = _builder.Build();

        index.GetUsers("Scenes/Main.slscene").Should().Equal(
            new ContentLink("/Code/Flow/GameFlow.cs", "Scenes/Main.slscene", "line 1", ContentLinkKind.Code));
        index.GetUses("/Code/Flow/GameFlow.cs").Should().ContainSingle();
        index.GetUses("Props/Crate.gltf").Should().Equal(
            new ContentLink("Props/Crate.gltf", "Props/Wood.png", "images[0]", ContentLinkKind.Import));
    }

    [Fact]
    public void KeepsUpWithFilesChangedAddedAndDeleted()
    {
        _builder
            .WithFile("Scenes/Town.slscene", """{ "entities": [] }""")
            .WithFile("Errands/Sweep.sldata", """{ "type": "errand", "id": "Errand.Sweep" }""");
        ReferenceIndex index = _builder.Build();
        int changes = 0;
        index.Changed += () => changes++;

        byte[] named = Encoding.UTF8.GetBytes("""{ "type": "errand", "id": "Errand.Sweep", "scene": "Scenes/Town.slscene" }""");
        _builder.Content.Write("Errands/Sweep.sldata", named);
        byte[] added = Encoding.UTF8.GetBytes("""{ "type": "errand", "id": "Errand.Dust", "scene": "Scenes/Town.slscene" }""");
        _builder.Content.Write("Errands/Dust.sldata", added);

        index.GetUsers("Scenes/Town.slscene").Select(link => link.From).Should().BeEquivalentTo(["Errands/Sweep.sldata", "Errands/Dust.sldata"]);
        changes.Should().Be(2);

        _builder.Content.Delete("Scenes/Town.slscene");

        index.Exists("Scenes/Town.slscene").Should().BeFalse();
        index.GetUsers("Scenes/Town.slscene").Should().HaveCount(2, "what names a missing file still names it, to be shown as missing");
    }

    [Fact]
    public void ListsTheFilesItHolds()
    {
        _builder
            .WithFile("Scenes/Town.slscene", """{ "entities": [] }""")
            .WithFile(".schemas/scene.schema.json", "{}")
            .WithCode("Flow/GameFlow.cs", "class GameFlow { }");

        ReferenceIndex index = _builder.Build();

        index.Exists("Scenes/Town.slscene").Should().BeTrue();
        index.Exists("/Code/Flow/GameFlow.cs").Should().BeTrue();
        index.Exists(".schemas/scene.schema.json").Should().BeFalse();
    }
}
