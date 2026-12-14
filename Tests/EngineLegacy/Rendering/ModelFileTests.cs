using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EngineLegacy.Rendering.Tests;

public sealed class ModelFileTests
{
    [Fact]
    public void ReadsWhatItWrites()
    {
        Vector4 orange = new(1, 0.5f, 0, 1);
        ModelData model = new TestModelBuilder().WithQuad(2).WithBaseColor(orange).WithRedBlueTexture().WithSecondJoint().Build();
        using MemoryStream stream = new();

        ModelFile.Write(model, stream);
        stream.Position = 0;
        ModelData read = ModelFile.Read(stream);

        MeshPart part = read.Parts.Should().ContainSingle().Subject;
        MeshPart written = model.Parts[0];
        part.Vertices.Should().Equal(written.Vertices);
        part.Indices.Should().Equal(written.Indices);
        part.Skin!.Influences.Should().Be(4);
        part.Skin.Data.Should().Equal(written.Skin!.Data);
        part.Skin.Method.Should().Be(SkinMethod.DualQuaternion);
        part.Skin.Blends.Should().BeNull();
        part.Material.BaseColor.Should().Be(orange);
        part.Material.BaseColorTexture!.Data.Should().Equal(written.Material.BaseColorTexture!.Data);
        stream.Position.Should().Be(stream.Length);
    }

    [Fact]
    public void ReadsEightJointSkinsAndTheBlendOfEachVertex()
    {
        ModelData built = new TestModelBuilder().WithQuad(1).Build();
        int[] joints = [.. Enumerable.Range(0, 32).Select(static slot => slot % 8)];
        float[] weights = [.. Enumerable.Range(0, 32).Select(static slot => (slot % 8) + 1f)];
        SkinData packed = SkinData.Pack(8, joints, weights);
        SkinData skin = packed with { Method = SkinMethod.Mixed, Blends = [255, 0, 128, 255] };
        MeshPart part = built.Parts[0] with { Skin = skin };
        ModelData model = new([part]);
        using MemoryStream stream = new();

        ModelFile.Write(model, stream);
        stream.Position = 0;
        ModelData read = ModelFile.Read(stream);

        SkinData readSkin = read.Parts[0].Skin!;
        readSkin.Influences.Should().Be(8);
        readSkin.Data.Should().Equal(skin.Data);
        readSkin.Method.Should().Be(SkinMethod.Mixed);
        readSkin.Blends.Should().Equal(255, 0, 128, 255);
    }

    [Fact]
    public void ReadsTheModelsMorphsAndHowEachMovesThePartsVertices()
    {
        ModelData model = new TestModelBuilder().WithQuad(1).WithSecondJoint().WithMorph("Smile", new Vector3(0, 0.5f, 0)).WithMorph("Blink", new Vector3(0.25f, 0, 0)).Build();
        using MemoryStream stream = new();

        ModelFile.Write(model, stream);
        stream.Position = 0;
        ModelData read = ModelFile.Read(stream);

        read.Morphs.Should().Equal("Smile", "Blink");
        MorphData morphs = read.Parts[0].Morphs!;
        MorphData written = model.Parts[0].Morphs!;
        morphs.Starts.Should().Equal(written.Starts);
        morphs.Deltas.Should().Equal(written.Deltas);
        stream.Position.Should().Be(stream.Length);
    }

    [Fact]
    public void ReadsARigidUntexturedModel()
    {
        ModelData model = new TestModelBuilder().WithQuad(1).Build();
        using MemoryStream stream = new();

        ModelFile.Write(model, stream);
        stream.Position = 0;
        ModelData read = ModelFile.Read(stream);

        read.Parts[0].Skin.Should().BeNull();
        read.Parts[0].Morphs.Should().BeNull();
        read.Morphs.Should().BeEmpty();
        read.Parts[0].Material.BaseColorTexture.Should().BeNull();
    }

    [Fact]
    public void ReadsTheNodesEachPartWasReadFrom()
    {
        ModelData built = new TestModelBuilder().WithQuad(1).Build();
        MeshPart named = built.Parts[0] with { Nodes = ["Handle.001", "door.1"] };
        ModelData model = new([named]);
        using MemoryStream stream = new();

        ModelFile.Write(model, stream);
        stream.Position = 0;
        ModelData read = ModelFile.Read(stream);

        read.Parts[0].Nodes.Should().Equal("Handle.001", "door.1");
    }

    [Fact]
    public void AFileThatIsNotAModelThrows()
    {
        using MemoryStream stream = new([1, 2, 3, 4, 5, 6, 7, 8]);

        Action read = () => ModelFile.Read(stream);

        read.Should().Throw<InvalidDataException>();
    }
}
