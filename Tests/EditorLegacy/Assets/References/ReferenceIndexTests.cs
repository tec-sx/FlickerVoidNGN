using System.Text;

using FlickerVoid.EditorLegacy.Assets.References;

namespace FlickerVoid.EditorLegacy.Assets.Tests.References;

public sealed class ReferenceIndexTests : IDisposable
{
    private readonly ReferenceIndexTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void LinksAFileToWhatItNamesAndBackWithWhereItIsNamed()
    {
        _builder
            .WithFile("Scenes/Town.fvscene", """{ "entities": [ { "name": "Sign", "components": { "signpost": { "errand": "Errands/Sweep.fvdata" } } } ] }""")
            .WithFile("Errands/Sweep.fvdata", """{ "type": "errand", "id": "Errand.Sweep", "scene": "Scenes/Town.fvscene" }""");

        ReferenceIndex index = _builder.Build();

        index.GetUses("Scenes/Town.fvscene").Should().Equal(
            new ContentLink("Scenes/Town.fvscene", "Errands/Sweep.fvdata", "Sign › signpost › errand", ContentLinkKind.Path));
        index.GetUsers("Scenes/Town.fvscene").Should().Equal(
            new ContentLink("Errands/Sweep.fvdata", "Scenes/Town.fvscene", "scene", ContentLinkKind.Path));
        index.GetId("Errands/Sweep.fvdata").Should().Be("Errand.Sweep");
    }

    [Fact]
    public void LinksTheProjectFileToTheContentItNames()
    {
        _builder
            .WithProject("Town.fvproject", """{ "game": "Source/Town.csproj", "startupScene": "Scenes/Town.fvscene", "splash": "Splash.jpg" }""")
            .WithFile("Scenes/Town.fvscene", """{ "entities": [] }""");

        ReferenceIndex index = _builder.Build();

        index.GetUsers("Scenes/Town.fvscene").Should().Equal(
            new ContentLink("Town.fvproject", "Scenes/Town.fvscene", "startupScene", ContentLinkKind.Path));
        index.Exists("Town.fvproject").Should().BeTrue();
        index.GetFullPath("Town.fvproject").Should().Be(Path.Combine(Path.GetDirectoryName(_builder.ContentFolder)!, "Town.fvproject"));
    }

    [Fact]
    public void LinksATagToTheDataAssetWhoseIdItIs()
    {
        _builder
            .WithFile("Scenes/Town.fvscene", """{ "entities": [ { "name": "Sign", "components": { "signpost": { "quest": "Errand.Dust" } } } ] }""")
            .WithFile("Errands/Sweep.fvdata", """{ "type": "errand", "id": "Errand.Sweep", "next": "Errand.Dust" }""")
            .WithFile("Errands/Dust.fvdata", """{ "type": "errand", "id": "Errand.Dust", "next": "Key.Cellar" }""");

        ReferenceIndex index = _builder.Build();

        index.GetUsers("Errands/Dust.fvdata").Should().BeEquivalentTo([
            new ContentLink("Scenes/Town.fvscene", "Errands/Dust.fvdata", "Sign › signpost › quest", ContentLinkKind.Id),
            new ContentLink("Errands/Sweep.fvdata", "Errands/Dust.fvdata", "next", ContentLinkKind.Id)]);
        index.GetUses("Errands/Dust.fvdata").Should().BeEmpty();
    }

    [Fact]
    public void LinksCodeToTheContentPathsItWritesAndModelsToTheFilesBesideThem()
    {
        _builder
            .WithFile("Scenes/Main.fvscene", """{ "entities": [] }""")
            .WithFile("Props/Crate.gltf", """{ "images": [ { "uri": "Wood.png" } ] }""")
            .WithFile("Props/Wood.png", "")
            .WithCode("Flow/GameFlow.cs", "class GameFlow { const string First = \"Scenes/Main.fvscene\"; }");

        ReferenceIndex index = _builder.Build();

        index.GetUsers("Scenes/Main.fvscene").Should().Equal(
            new ContentLink("/Code/Flow/GameFlow.cs", "Scenes/Main.fvscene", "line 1", ContentLinkKind.Code));
        index.GetUses("/Code/Flow/GameFlow.cs").Should().ContainSingle();
        index.GetUses("Props/Crate.gltf").Should().Equal(
            new ContentLink("Props/Crate.gltf", "Props/Wood.png", "images[0]", ContentLinkKind.Import));
    }

    [Fact]
    public void KeepsUpWithFilesChangedAddedAndDeleted()
    {
        _builder
            .WithFile("Scenes/Town.fvscene", """{ "entities": [] }""")
            .WithFile("Errands/Sweep.fvdata", """{ "type": "errand", "id": "Errand.Sweep" }""");
        ReferenceIndex index = _builder.Build();
        int changes = 0;
        index.Changed += () => changes++;

        byte[] named = Encoding.UTF8.GetBytes("""{ "type": "errand", "id": "Errand.Sweep", "scene": "Scenes/Town.fvscene" }""");
        _builder.Content.Write("Errands/Sweep.fvdata", named);
        byte[] added = Encoding.UTF8.GetBytes("""{ "type": "errand", "id": "Errand.Dust", "scene": "Scenes/Town.fvscene" }""");
        _builder.Content.Write("Errands/Dust.fvdata", added);

        index.GetUsers("Scenes/Town.fvscene").Select(link => link.From).Should().BeEquivalentTo(["Errands/Sweep.fvdata", "Errands/Dust.fvdata"]);
        changes.Should().Be(2);

        _builder.Content.Delete("Scenes/Town.fvscene");

        index.Exists("Scenes/Town.fvscene").Should().BeFalse();
        index.GetUsers("Scenes/Town.fvscene").Should().HaveCount(2, "what names a missing file still names it, to be shown as missing");
    }

    [Fact]
    public void ListsTheFilesItHolds()
    {
        _builder
            .WithFile("Scenes/Town.fvscene", """{ "entities": [] }""")
            .WithFile(".schemas/scene.schema.json", "{}")
            .WithCode("Flow/GameFlow.cs", "class GameFlow { }");

        ReferenceIndex index = _builder.Build();

        index.Exists("Scenes/Town.fvscene").Should().BeTrue();
        index.Exists("/Code/Flow/GameFlow.cs").Should().BeTrue();
        index.Exists(".schemas/scene.schema.json").Should().BeFalse();
    }
}
