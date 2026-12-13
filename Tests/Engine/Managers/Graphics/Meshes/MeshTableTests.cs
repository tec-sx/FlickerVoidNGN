using System;
using System.Numerics;
using System.Runtime.InteropServices;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Resources;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.SLMath;

namespace Straylight.Engine.Managers.Graphics.Tests.Meshes;

public sealed class MeshTableTests : IDisposable
{
    private static readonly Vector3[] Quad = new Vector3[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1) };
    private static readonly uint[] QuadIndices = new uint[] { 0, 1, 2, 0, 2, 3 };
    private static readonly Vector3[] Triangle = new Vector3[] { new Vector3(0, 2, 0), new Vector3(1, 2, 0), new Vector3(0, 3, 0) };
    private static readonly uint[] TriangleIndices = new uint[] { 0, 1, 2 };

    private readonly GraphicsManagerTestsBuilder _builder = new GraphicsManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsAModelTheContentBuildBakedIntoTwoStreams()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices, "Lid");
        ModelFileWriter.Part handle = model.Add(Triangle, TriangleIndices, "Handle");
        handle.Color = new Vector4(1, 0, 0, 1);
        _builder.Files.Add("Props/Crate.fvmodel", model.Write());
        GraphicsManager graphics = _builder.Build();

        MeshHandle crate = graphics.Meshes.Load("Props/Crate.glb");

        ref readonly MeshBuffers buffers = ref graphics.Meshes.GetBuffers(crate);
        buffers.VertexCount.Should().Be(7);
        buffers.IndexCount.Should().Be(9);
        buffers.PositionsIndex.Should().Be(buffers.Positions!.BindlessIndex).And.NotBe(BindlessIndex.None);
        ReadOnlySpan<MeshPart> parts = graphics.Meshes.GetParts(crate);
        parts.Length.Should().Be(2);
        parts[1].FirstIndex.Should().Be(6);
        parts[1].IndexCount.Should().Be(3);
        parts[1].FirstVertex.Should().Be(4);
        parts[1].VertexCount.Should().Be(3);
        parts[1].BaseColor.Should().Be(new Vector4(1, 0, 0, 1));
        parts[1].Texture.IsNone.Should().BeTrue();
        Vector3[] positions = ReadBack<Vector3>(graphics.Device, buffers.Positions!);
        positions.Should().Equal(Quad[0], Quad[1], Quad[2], Quad[3], Triangle[0], Triangle[1], Triangle[2]);
        VertexAttributes[] attributes = ReadBack<VertexAttributes>(graphics.Device, buffers.Attributes!);
        attributes[5].Normal.Should().Be(Vector3.UnitY);
        attributes[5].Uv.Should().Be(new Vector2(1, 0));
        uint[] indices = ReadBack<uint>(graphics.Device, buffers.Indices!);
        indices.Should().Equal(0u, 1u, 2u, 0u, 2u, 3u, 4u, 5u, 6u);
        graphics.Meshes.GetName(crate).Should().Be("Props/Crate.fvmodel");
        graphics.Meshes.GetLevelCount(crate).Should().Be(1);
        graphics.Meshes.GetLevelParts(crate, 0).ToArray().Should().Equal(0, 1);
        graphics.Meshes.GetSkins(crate).IsEmpty.Should().BeTrue();
        graphics.Meshes.Count.Should().Be(1);
    }

    [Fact]
    public void GivesTheSameHandleTheNextTime()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        _builder.Files.Add("Crate.fvmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;

        MeshHandle first = meshes.Load("Crate.glb");
        MeshHandle second = meshes.Load("./Crate.gltf");
        MeshHandle bySource;
        MeshHandle byBuilt;
        bool foundSource = meshes.TryFind("Crate.glb", out bySource);
        bool foundBuilt = meshes.TryFind("Crate.fvmodel", out byBuilt);

        second.Should().Be(first);
        foundSource.Should().BeTrue();
        foundBuilt.Should().BeTrue();
        bySource.Should().Be(first);
        byBuilt.Should().Be(first);
        meshes.Count.Should().Be(1);
    }

    [Fact]
    public void KeepsTheBallAndBoxAroundTheVerticesAndWhereMorphsReach()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        model.Morph("Smile");
        ModelFileWriter.Part face = model.Add(Triangle, TriangleIndices, "Face");
        face.Skin = MakeSkin(3, 0, 1, 2);
        face.MorphStarts = new int[] { 0, 0, 1, 1 };
        face.Deltas.Add(new ModelFileWriter.Delta(0, new Vector3(0, 0, 2)));
        _builder.Files.Add("Head.fvmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;

        MeshHandle head = meshes.Load("Head.glb");

        Bounds box = meshes.GetBox(head);
        box.Min.Should().Be(new Vector3(-1, 0, -2), "the morph can move the vertex at (1, 2, 0) two units every way");
        box.Max.Should().Be(new Vector3(3, 4, 2));
        BoundingSphere ball = meshes.GetBounds(head);
        ball.Center.Should().Be(box.Center);
        float farthest = Vector3.Distance(new Vector3(0, 0, 1), box.Center);
        ball.Radius.Should().BeApproximately(farthest, 1e-4f, "the quad's far corner lies farther than the morphed vertex reaches");
        meshes.GetMorphs(head).ToArray().Should().Equal("Smile");
    }

    [Fact]
    public void DrawsTheLevelsOfDetailTheNodesName()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices, "Body", "Root");
        model.Add(Quad, QuadIndices, "Body_LOD1", "Root");
        model.Add(Triangle, TriangleIndices, "Hat");
        model.Add(Triangle, TriangleIndices, "Mesh", "Body_LOD2");
        _builder.Files.Add("Statue.fvmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;

        MeshHandle statue = meshes.Load("Statue.glb");

        meshes.GetLevelCount(statue).Should().Be(3);
        meshes.GetLevelParts(statue, 0).ToArray().Should().Equal(0, 2);
        meshes.GetLevelParts(statue, 1).ToArray().Should().Equal(1, 2);
        meshes.GetLevelParts(statue, 2).ToArray().Should().Equal(2, 3);
    }

    [Fact]
    public void MakesThePartsPaintingsAndReleasesThemWithTheMesh()
    {
        ModelFileWriter model = new ModelFileWriter();
        ModelFileWriter.Part lid = model.Add(Quad, QuadIndices);
        lid.Texture = MakeImage(4, 2);
        _builder.Files.Add("Crate.fvmodel", model.Write());
        GraphicsManager graphics = _builder.Build();

        MeshHandle crate = graphics.Meshes.Load("Crate.glb");
        TextureHandle painting = graphics.Meshes.GetParts(crate)[0].Texture;
        GpuTexture texture = graphics.Textures.Get(painting)!;
        graphics.Meshes.Release(crate);

        texture.Description.Width.Should().Be(4);
        texture.Description.Height.Should().Be(2);
        graphics.Textures.Get(painting).Should().BeNull("the mesh owned its painting");
        graphics.Textures.Count.Should().Be(0);
    }

    [Fact]
    public void KeepsASkinnedPartsJointsBlendsAndMorphsInOneBuffer()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Morph("Blink");
        model.Morph("Smile");
        ModelFileWriter.Part face = model.Add(Triangle, TriangleIndices);
        face.Skin = MakeSkin(3, 0, 5, 2);
        face.Method = (int)SkinMethod.Mixed;
        face.Blends = new byte[] { 255, 0, 255 };
        face.MorphStarts = new int[] { 0, 1, 1, 2 };
        face.Deltas.Add(new ModelFileWriter.Delta(1, new Vector3(0, 0.1f, 0)));
        face.Deltas.Add(new ModelFileWriter.Delta(0, new Vector3(0.1f, 0, 0)));
        _builder.Files.Add("Face.fvmodel", model.Write());
        GraphicsManager graphics = _builder.Build();

        MeshHandle head = graphics.Meshes.Load("Face.glb");

        PartSkin skin = graphics.Meshes.GetSkins(head)[0];
        skin.IsSkinned.Should().BeTrue();
        skin.Influences.Should().Be(4);
        skin.Method.Should().Be(SkinMethod.Mixed);
        skin.JointCount.Should().Be(6);
        skin.MorphCount.Should().Be(2);
        skin.BlendsOffset.Should().Be(36u);
        skin.MorphsOffset.Should().Be(40u, "the three blend bytes take four");
        byte[] bytes = ReadBack<byte>(graphics.Device, skin.Buffer!);
        bytes.AsSpan(0, 36).ToArray().Should().Equal(face.Skin);
        bytes.AsSpan(36, 3).ToArray().Should().Equal(face.Blends);
        uint deltas = BitConverter.ToUInt32(bytes, 40);
        deltas.Should().Be(40u + 4 + 16);
        BitConverter.ToInt32(bytes, 44 + 12).Should().Be(2, "the last start is one past the last move");
        BitConverter.ToInt32(bytes, (int)deltas).Should().Be(1);
        bytes.Length.Should().Be((int)deltas + 56);
    }

    [Fact]
    public void TellsWhyAModelCannotBeRead()
    {
        ModelFileWriter old = new ModelFileWriter();
        old.Version = 3;
        ModelFileWriter wrong = new ModelFileWriter();
        wrong.Add(Triangle, new uint[] { 0, 1, 3 });
        ModelFileWriter whole = new ModelFileWriter();
        whole.Add(Quad, QuadIndices);
        byte[] written = whole.Write();
        _builder.Files.Add("Old.fvmodel", old.Write());
        _builder.Files.Add("Wrong.fvmodel", wrong.Write());
        _builder.Files.Add("Short.fvmodel", written.AsSpan(0, written.Length - 12).ToArray());
        _builder.Files.Add("Notes.fvmodel", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 });
        MeshTable meshes = _builder.Build().Meshes;

        string[] paths = new string[] { "Missing.glb", "Old.glb", "Wrong.glb", "Short.glb", "Notes.glb" };
        string?[] problems = new string?[paths.Length];
        for (int index = 0; index < paths.Length; index++)
        {
            MeshHandle mesh;
            bool loaded = meshes.TryLoad(paths[index], out mesh, out problems[index]);
            loaded.Should().BeFalse();
            mesh.IsNone.Should().BeTrue();
        }

        Action load = () => meshes.Load("Missing.glb");

        problems[0].Should().Contain("Missing.fvmodel").And.Contain("content build");
        problems[1].Should().Contain("version 3");
        problems[2].Should().Contain("vertex 3");
        problems[3].Should().Contain("ends");
        problems[4].Should().Contain("not a model file");
        load.Should().Throw<ResourceException>().Where(exception => exception.Path == "Missing.fvmodel");
        meshes.Count.Should().Be(0);
    }

    [Fact]
    public void ReadsAChangedModelAgainBehindTheSameHandle()
    {
        ModelFileWriter first = new ModelFileWriter();
        ModelFileWriter.Part lid = first.Add(Quad, QuadIndices);
        lid.Texture = MakeImage(2, 2);
        _builder.Files.Add("Crate.fvmodel", first.Write());
        GraphicsManager graphics = _builder.Build();
        MeshHandle crate = graphics.Meshes.Load("Crate.glb");
        TextureHandle oldPainting = graphics.Meshes.GetParts(crate)[0].Texture;

        ModelFileWriter second = new ModelFileWriter();
        second.Add(Triangle, TriangleIndices);
        ModelFileWriter.Part painted = second.Add(Quad, QuadIndices);
        painted.Texture = MakeImage(8, 8);
        _builder.Files.Add("Crate.fvmodel", second.Write());
        _builder.Resources.NotifyChanged("Crate.fvmodel");
        _builder.Resources.DeliverChanges();

        graphics.Meshes.GetBuffers(crate).VertexCount.Should().Be(7);
        ReadOnlySpan<MeshPart> parts = graphics.Meshes.GetParts(crate);
        parts.Length.Should().Be(2);
        graphics.Textures.Get(oldPainting).Should().BeNull();
        graphics.Textures.Get(parts[1].Texture)!.Description.Width.Should().Be(8);
        graphics.Textures.Count.Should().Be(1);
    }

    [Fact]
    public void KeepsTheLastContentsWhenTheChangedFileIsBroken()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        _builder.Files.Add("Crate.fvmodel", model.Write());
        GraphicsManager graphics = _builder.Build();
        MeshHandle crate = graphics.Meshes.Load("Crate.glb");

        _builder.Files.Add("Crate.fvmodel", new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 });
        _builder.Resources.NotifyChanged("Crate.fvmodel");
        _builder.Resources.DeliverChanges();

        graphics.Meshes.GetBuffers(crate).VertexCount.Should().Be(4);
        graphics.Meshes.GetParts(crate).Length.Should().Be(1);
    }

    [Fact]
    public void TakesAMeshSomebodyMadeAndItsEdits()
    {
        MeshTable meshes = _builder.Build().Meshes;
        VertexAttributes up = new VertexAttributes(Vector3.UnitY, Vector2.Zero);
        VertexAttributes[] attributes = new VertexAttributes[] { up, up, up, up };
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, 6, 0, 4) };
        MeshData floor = new MeshData();
        floor.Positions = Quad;
        floor.Attributes = attributes;
        floor.Indices = QuadIndices;
        floor.Parts = parts;

        MeshHandle made = meshes.Add("Greybox 12", floor);
        MeshData raised = floor;
        Vector3[] higher = new Vector3[] { new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(0, 1, 1) };
        raised.Positions = higher;
        meshes.Update(made, raised);
        MeshHandle found;
        bool known = meshes.TryFind("Greybox 12", out found);

        known.Should().BeTrue();
        found.Should().Be(made);
        meshes.GetBox(made).Min.Y.Should().Be(1);
        meshes.GetLevelParts(made, 0).ToArray().Should().Equal(0);
        meshes.GetName(made).Should().Be("Greybox 12");
    }

    [Fact]
    public void RefusesAMeshWhoseNumbersDontHoldTogether()
    {
        MeshTable meshes = _builder.Build().Meshes;
        VertexAttributes up = new VertexAttributes(Vector3.UnitY, Vector2.Zero);
        VertexAttributes[] attributes = new VertexAttributes[] { up, up, up, up };
        VertexAttributes[] tooFew = new VertexAttributes[] { up, up };
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, 6, 0, 4) };
        MeshPart[] narrow = new MeshPart[] { new MeshPart(0, 6, 0, 3) };
        int[] levelParts = new int[] { 0, 1 };
        int[] levelStarts = new int[] { 0, 2 };

        Action fewAttributes = () => meshes.Add("A", Make(Quad, tooFew, parts, levelParts, levelStarts, false));
        Action outsidePart = () => meshes.Add("B", Make(Quad, attributes, narrow, levelParts, levelStarts, false));
        Action missingLevelPart = () => meshes.Add("C", Make(Quad, attributes, parts, levelParts, levelStarts, true));

        fewAttributes.Should().Throw<ArgumentException>().WithMessage("*attributes*");
        outsidePart.Should().Throw<ArgumentException>().WithMessage("*vertex 3*");
        missingLevelPart.Should().Throw<ArgumentException>().WithMessage("*part 1*");
        meshes.Count.Should().Be(0);
    }

    [Fact]
    public void ForgetsAReleasedMeshAndReadsNothingForIt()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        _builder.Files.Add("Crate.fvmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;
        MeshHandle crate = meshes.Load("Crate.glb");

        meshes.Release(crate);
        MeshHandle again = meshes.Load("Crate.glb");
        Action releaseTwice = () => meshes.Release(crate);

        meshes.GetParts(crate).IsEmpty.Should().BeTrue();
        meshes.GetBuffers(crate).Positions.Should().BeNull();
        meshes.GetBuffers(crate).PositionsIndex.Should().Be(BindlessIndex.None);
        meshes.GetBounds(crate).Radius.Should().Be(0);
        meshes.GetLevelCount(crate).Should().Be(0);
        meshes.GetName(crate).Should().BeNull();
        meshes.GetParts(MeshHandle.None).IsEmpty.Should().BeTrue();
        again.Should().NotBe(crate);
        again.Value.Index.Should().Be(crate.Value.Index, "the row is given out again, with the next generation");
        releaseTwice.Should().Throw<ArgumentException>();
    }

    private static MeshData Make(Vector3[] positions, VertexAttributes[] attributes, MeshPart[] parts, int[] levelParts, int[] levelStarts, bool levels)
    {
        MeshData data = new MeshData();
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = QuadIndices;
        data.Parts = parts;
        if (levels)
        {
            data.LevelParts = levelParts;
            data.LevelStarts = levelStarts;
        }

        return data;
    }

    // Four joints a vertex: the vertex's joint first with all the weight, then three unweighted ones.
    private static byte[] MakeSkin(int vertexCount, params int[] joints)
    {
        byte[] skin = new byte[vertexCount * 12];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            int at = vertex * 12;
            skin[at] = (byte)joints[vertex];
            skin[at + 1] = (byte)(joints[vertex] >> 8);
            skin[at + 8] = 255;
        }

        return skin;
    }

    private static byte[] MakeImage(int width, int height)
    {
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        byte[] pixels = new byte[description.GetDataSize()];
        return DdsFile.Write(description, pixels);
    }

    private static T[] ReadBack<T>(GraphicsDevice device, GpuBuffer buffer)
        where T : unmanaged
    {
        long size = buffer.Description.Size;
        BufferDescription description = new BufferDescription(size, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(description);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(buffer, ResourceState.CopySource);
        commands.CopyBuffer(buffer, 0, readback, 0, size);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        int count = (int)(size / Marshal.SizeOf<T>());
        T[] items = new T[count];
        Span<byte> bytes = MemoryMarshal.AsBytes(items.AsSpan());
        readback.Read(bytes);
        return items;
    }
}
