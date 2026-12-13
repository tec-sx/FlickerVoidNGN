using System.Text;

using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Content;

public sealed class ContentNamesTests : IDisposable
{
    private readonly ContentNamesTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ReadsTheFilesAndTagsASceneNamesWithTheEntityAndComponentTheyAreIn()
    {
        NamedContent named = _builder.Read("Scenes/Town.fvscene", """
            // Comments and trailing commas, as content files may have.
            { "entities": [
                { "name": "Well", "components": { "transform": {} } },
                { "name": "Gate", "parent": "Well", "template": "Templates/Gate.fventity", "components": {
                    "gate": { "chore": "Chores/Sweep.fvdata", "meshes": ["Gate.glb", "", "Bars.glb"], "opens": "Key.Gate", "keys": ["Key.Old"], "next": "Well" },
                    "unknown": { "chore": "Chores/Gone.fvdata" } } }, ] }
            """);

        named.Files.Should().Equal(
            new ContentName("Templates/Gate.fventity", "Gate › template"),
            new ContentName("Chores/Sweep.fvdata", "Gate › gate › chore"),
            new ContentName("Gate.glb", "Gate › gate › meshes[0]"),
            new ContentName("Bars.glb", "Gate › gate › meshes[2]"));
        named.Tags.Should().Equal(
            new ContentName("Key.Gate", "Gate › gate › opens"),
            new ContentName("Key.Old", "Gate › gate › keys[0]"));
        named.Id.Should().BeNull();
    }

    [Fact]
    public void ReadsATemplatesBaseAndComponents()
    {
        NamedContent named = _builder.Read("Templates/Gate.fventity", """{ "base": "Templates/Door.fventity", "components": { "gate": { "chore": "Chores/Sweep.fvdata" } } }""");

        named.Files.Should().Equal(
            new ContentName("Templates/Door.fventity", "base"),
            new ContentName("Chores/Sweep.fvdata", "gate › chore"));
    }

    [Fact]
    public void ReadsADataAssetsIdApartFromTheTagsItNames()
    {
        NamedContent named = _builder.Read("Chores/Sweep.fvdata", """
            { "type": "chore", "id": "Chore.Sweep", "title": { "key": "Chore.Sweep.Title", "text": "Sweep" },
              "steps": [ { "$type": "visit", "scene": "Scenes/Town.fvscene", "chore": "Chore.Dust" } ] }
            """);

        named.Id.Should().Be("Chore.Sweep");
        named.Files.Should().Equal(new ContentName("Scenes/Town.fvscene", "steps[0] › scene"));
        named.Tags.Should().Equal(new ContentName("Chore.Dust", "steps[0] › chore"));
    }

    [Fact]
    public void ReadsTableRowsAndTheFileKindsModulesAdd()
    {
        NamedContent table = _builder.Read("Prices.fvtable", """{ "type": "price", "rows": { "Cheap": { "chore": "Chores/Sweep.fvdata" } } }""");
        NamedContent route = _builder.Read("Home.fvroute", """{ "chores": ["Chores/Sweep.fvdata", "Chores/Dust.fvdata"] }""");

        table.Files.Should().Equal(new ContentName("Chores/Sweep.fvdata", "Cheap › chore"));
        route.Files.Should().Equal(
            new ContentName("Chores/Sweep.fvdata", "chores[0]"),
            new ContentName("Chores/Dust.fvdata", "chores[1]"));
    }

    [Fact]
    public void NamesNothingForFilesItCantRead()
    {
        _builder.Read("Broken.fvscene", """{ "entities": [""").Files.Should().BeEmpty();
        _builder.Read("Chores/Odd.fvdata", """{ "type": "unknown" }""").Files.Should().BeEmpty();
        _builder.Read("Paper.png", "not json").Files.Should().BeEmpty();
    }

    [Fact]
    public void FindsTheContentPathsCodeWritesAsTextWithTheirLines()
    {
        string code = """
            namespace Game;
            // "Scenes/Old.fvscene" in a comment counts too: the viewer would rather show it than miss it.
            public static class Flow
            {
                public const string First = "Scenes/Main.fvscene";
                public static string Name => "Main";
                public static string Picture => $"Paintings/{Name}.png";
                public static string[] Sounds = ["Sounds/Door.fvsound", "Sounds/Key.wav"];
            }
            """;

        IReadOnlyList<ContentName> named = ContentNames.ReadCode(code);

        named.Should().Equal(
            new ContentName("Scenes/Old.fvscene", "line 2"),
            new ContentName("Scenes/Main.fvscene", "line 5"),
            new ContentName("Sounds/Door.fvsound", "line 8"),
            new ContentName("Sounds/Key.wav", "line 8"));
    }

    [Fact]
    public void FindsTheImagesAndBuffersAModelKeepsBesideIt()
    {
        string gltf = """
            { "images": [ { "uri": "Textures/Wood%20Dark.png" }, { "uri": "data:image/png;base64,AAAA" }, { "bufferView": 0 } ],
              "buffers": [ { "uri": "Crate.bin", "byteLength": 4 } ] }
            """;
        byte[] text = Encoding.UTF8.GetBytes(gltf);
        byte[] binary = MakeGlb(gltf);

        IReadOnlyList<ContentName> fromText = ContentNames.ReadModel("Props/Crate.gltf", text);
        IReadOnlyList<ContentName> fromBinary = ContentNames.ReadModel("Props/Crate.glb", binary);

        ContentName[] expected = [new("Props/Textures/Wood Dark.png", "images[0]"), new("Props/Crate.bin", "buffers[0]")];
        fromText.Should().Equal(expected);
        fromBinary.Should().Equal(expected);
        ContentNames.ReadModel("Props/Broken.glb", [1, 2, 3]).Should().BeEmpty();
    }

    /// <summary>A binary glTF holding the JSON chunk only.</summary>
    private static byte[] MakeGlb(string json)
    {
        byte[] chunk = Encoding.UTF8.GetBytes(json);
        int padded = (chunk.Length + 3) / 4 * 4;
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        writer.Write(0x46546C67u);
        writer.Write(2u);
        writer.Write((uint)(12 + 8 + padded));
        writer.Write((uint)padded);
        writer.Write(0x4E4F534Au);
        writer.Write(chunk);
        for (int index = chunk.Length; index < padded; index++)
        {
            writer.Write((byte)' ');
        }

        writer.Flush();
        return stream.ToArray();
    }
}
