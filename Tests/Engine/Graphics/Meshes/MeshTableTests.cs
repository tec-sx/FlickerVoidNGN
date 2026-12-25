using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Resources;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Tests.Meshes;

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
        _builder.Files.Add("Props/Crate.slmodel", model.Write());
        GraphicsManager graphics = _builder.Build();

        Mesh loaded = _builder.Resources.Load<Mesh>("Props/Crate.slmodel");

        MeshHandle crate = loaded.Handle;
        ref readonly MeshPlace place = ref graphics.Meshes.GetPlace(crate);
        place.VertexCount.Should().Be(7);
        place.IndexCount.Should().Be(9);
        place.Vertices.Buffer.Should().BeSameAs(place.Buffer);
        place.Vertices.PreviousPositions.Should().Be(place.Vertices.Positions);
        ReadOnlySpan<MeshPart> parts = graphics.Meshes.GetParts(crate);
        parts.Length.Should().Be(2);
        parts[1].FirstIndex.Should().Be(6);
        parts[1].IndexCount.Should().Be(3);
        parts[1].FirstVertex.Should().Be(4);
        parts[1].VertexCount.Should().Be(3);
        parts[1].BaseColor.Should().Be(new Vector4(1, 0, 0, 1));
        parts[1].Texture.IsNone.Should().BeTrue();
        Vector3[] positions = ReadBack<Vector3>(graphics.Device, place.Buffer!, place.Vertices.Positions, 7);
        positions.Should().Equal(Quad[0], Quad[1], Quad[2], Quad[3], Triangle[0], Triangle[1], Triangle[2]);
        VertexAttributes[] attributes = ReadBack<VertexAttributes>(graphics.Device, place.Buffer!, place.Vertices.Attributes, 7);
        attributes[5].Normal.Should().Be(Vector3.UnitY);
        attributes[5].Uv.Should().Be(new Vector2(1, 0));
        uint[] indices = ReadBack<uint>(graphics.Device, place.Buffer!, place.FirstIndex * 4L, 9);
        indices.Should().Equal(0u, 1u, 2u, 0u, 2u, 3u, 4u, 5u, 6u);
        graphics.Meshes.GetName(crate).Should().Be("Props/Crate.slmodel");
        graphics.Meshes.GetLevelCount(crate).Should().Be(1);
        graphics.Meshes.GetLevelParts(crate, 0).ToArray().Should().Equal(0, 1);
        graphics.Meshes.GetSkins(crate).IsEmpty.Should().BeTrue();
        graphics.Meshes.Count.Should().Be(1);
        loaded.Name.Should().Be("Props/Crate.slmodel");
        loaded.PartCount.Should().Be(2);
        loaded.LevelCount.Should().Be(1);
        loaded.JointCount.Should().Be(0);
        loaded.Morphs.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void GivesTheSameMeshTheNextTime()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        _builder.Files.Add("Crate.slmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;

        Mesh first = _builder.Resources.Load<Mesh>("Crate.slmodel");
        Mesh second = _builder.Resources.Load<Mesh>("./Crate.slmodel");
        MeshHandle found;
        bool known = meshes.TryFind("Crate.slmodel", out found);

        second.Should().BeSameAs(first);
        known.Should().BeTrue();
        found.Should().Be(first.Handle);
        meshes.Count.Should().Be(1);
    }

    [Fact]
    public void GivesTheBuiltFileOfAModelsSource()
    {
        string glb = MeshTable.GetBuiltPath("Props/Crate.glb");
        string gltf = MeshTable.GetBuiltPath("./Props/Crate.gltf");

        glb.Should().Be("Props/Crate.slmodel");
        gltf.Should().Be("Props/Crate.slmodel");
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
        _builder.Files.Add("Head.slmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;

        Mesh loaded = _builder.Resources.Load<Mesh>("Head.slmodel");

        MeshHandle head = loaded.Handle;
        Bounds box = meshes.GetBox(head);
        box.Min.Should().Be(new Vector3(-1, 0, -2), "the morph can move the vertex at (1, 2, 0) two units every way");
        box.Max.Should().Be(new Vector3(3, 4, 2));
        BoundingSphere ball = meshes.GetBounds(head);
        ball.Center.Should().Be(box.Center);
        float farthest = Vector3.Distance(new Vector3(0, 0, 1), box.Center);
        ball.Radius.Should().BeApproximately(farthest, 1e-4f, "the quad's far corner lies farther than the morphed vertex reaches");
        meshes.GetMorphs(head).ToArray().Should().Equal("Smile");
        loaded.Box.Should().Be(box);
        loaded.Sphere.Should().Be(ball);
        loaded.Morphs.ToArray().Should().Equal("Smile");
        loaded.JointCount.Should().Be(3, "the face's vertices name joints 0 to 2");
    }

    [Fact]
    public void DrawsTheLevelsOfDetailTheNodesName()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices, "Body", "Root");
        model.Add(Quad, QuadIndices, "Body_LOD1", "Root");
        model.Add(Triangle, TriangleIndices, "Hat");
        model.Add(Triangle, TriangleIndices, "Mesh", "Body_LOD2");
        _builder.Files.Add("Statue.slmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;

        Mesh loaded = _builder.Resources.Load<Mesh>("Statue.slmodel");

        MeshHandle statue = loaded.Handle;
        loaded.LevelCount.Should().Be(3);

        meshes.GetLevelCount(statue).Should().Be(3);
        meshes.GetLevelParts(statue, 0).ToArray().Should().Equal(0, 2);
        meshes.GetLevelParts(statue, 1).ToArray().Should().Equal(1, 2);
        meshes.GetLevelParts(statue, 2).ToArray().Should().Equal(2, 3);
    }

    [Fact]
    public void ReadsBackMeshesWithTheTrianglesOfTheirFinestLevel()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices, "Body_LOD1", "Root");
        model.Add(Quad, QuadIndices, "Body", "Root");
        model.Add(Triangle, TriangleIndices, "Hat");
        _builder.Files.Add("Statue.slmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;
        Mesh statue = _builder.Resources.Load<Mesh>("Statue.slmodel");
        VertexAttributes[] attributes = new VertexAttributes[4];
        Array.Fill(attributes, new VertexAttributes(Vector3.UnitY, new Vector2(3, 5)));
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, 6, 0, 4) };
        MeshData data = new MeshData { Positions = Quad, Attributes = attributes, Indices = QuadIndices, Parts = parts };
        Mesh lid = meshes.Add("Lid", data);
        Mesh nothing = meshes.Add("Nothing", new MeshData());

        MeshCopy[] copies = meshes.Read(new Mesh[] { statue, nothing, lid });

        copies.Should().HaveCount(3);
        copies[0].Positions.Should().Equal(Quad[0], Quad[1], Quad[2], Quad[3], Quad[0], Quad[1], Quad[2], Quad[3], Triangle[0], Triangle[1], Triangle[2]);
        copies[0].Attributes[9].Normal.Should().Be(Vector3.UnitY);
        copies[0].Parts.Should().Equal(1, 2);
        copies[0].Starts.Should().Equal(0, 6, 9);
        copies[0].Indices.Should().Equal(4u, 5u, 6u, 4u, 6u, 7u, 8u, 9u, 10u);
        copies[1].Positions.Should().BeEmpty();
        copies[1].Indices.Should().BeEmpty();
        copies[1].Starts.Should().Equal(0);
        copies[2].Positions.Should().Equal(Quad);
        copies[2].Attributes[3].Uv.Should().Be(new Vector2(3, 5));
        copies[2].Indices.Should().Equal(QuadIndices);
        copies[2].Version.Should().Be(lid.Version);
    }

    [Fact]
    public void AMeshsVersionTellsWhetherACopyIsOld()
    {
        MeshTable meshes = _builder.Build().Meshes;
        VertexAttributes[] attributes = new VertexAttributes[4];
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, 6, 0, 4) };
        MeshData data = new MeshData { Positions = Quad, Attributes = attributes, Indices = QuadIndices, Parts = parts };
        Mesh lid = meshes.Add("Lid", data);
        MeshCopy before = meshes.Read(new Mesh[] { lid })[0];
        Vector3[] raised = new Vector3[4];
        for (int corner = 0; corner < raised.Length; corner++)
        {
            raised[corner] = Quad[corner] + Vector3.UnitY;
        }

        data.Positions = raised;
        meshes.Update(lid, data);

        lid.Version.Should().NotBe(before.Version);
        MeshCopy after = meshes.Read(new Mesh[] { lid })[0];
        after.Positions.Should().Equal(raised);
        after.Version.Should().Be(lid.Version);
        lid.Dispose();
        meshes.Read(new Mesh[] { lid })[0].Positions.Should().BeEmpty("there is none any more");
    }

    [Fact]
    public void MakesThePartsPaintingsAndReleasesThemWithTheMesh()
    {
        ModelFileWriter model = new ModelFileWriter();
        ModelFileWriter.Part lid = model.Add(Quad, QuadIndices);
        lid.Texture = MakeImage(4, 2);
        _builder.Files.Add("Crate.slmodel", model.Write());
        GraphicsManager graphics = _builder.Build();

        Mesh crate = _builder.Resources.Load<Mesh>("Crate.slmodel");
        TextureHandle painting = graphics.Meshes.GetParts(crate.Handle)[0].Texture;
        GpuTexture texture = graphics.Textures.Get(painting)!;
        crate.Dispose();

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
        _builder.Files.Add("Face.slmodel", model.Write());
        GraphicsManager graphics = _builder.Build();

        Mesh head = _builder.Resources.Load<Mesh>("Face.slmodel");

        PartSkin skin = graphics.Meshes.GetSkins(head.Handle)[0];
        skin.IsSkinned.Should().BeTrue();
        skin.Influences.Should().Be(4);
        skin.Method.Should().Be(SkinMethod.Mixed);
        skin.JointCount.Should().Be(6);
        skin.MorphCount.Should().Be(2);
        skin.BlendsOffset.Should().Be(skin.Start + 36u);
        skin.MorphsOffset.Should().Be(skin.Start + 40u, "the three blend bytes take four");
        ref readonly MeshPlace place = ref graphics.Meshes.GetPlace(head.Handle);
        int length = (int)(place.Range.Start + place.Range.Size - skin.Start);
        byte[] bytes = ReadBack<byte>(graphics.Device, place.Buffer!, skin.Start, length);
        bytes.AsSpan(0, 36).ToArray().Should().Equal(face.Skin);
        bytes.AsSpan(36, 3).ToArray().Should().Equal(face.Blends);
        uint deltas = BitConverter.ToUInt32(bytes, 40) - skin.Start;
        deltas.Should().Be(40u + 4 + 16);
        BitConverter.ToInt32(bytes, 44 + 12).Should().Be(2, "the last start is one past the last move");
        BitConverter.ToInt32(bytes, (int)deltas).Should().Be(1);
        bytes.Length.Should().Be((int)deltas + 56);
        head.JointCount.Should().Be(6);
        head.Morphs.ToArray().Should().Equal("Blink", "Smile");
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
        _builder.Files.Add("Old.slmodel", old.Write());
        _builder.Files.Add("Wrong.slmodel", wrong.Write());
        _builder.Files.Add("Short.slmodel", written.AsSpan(0, written.Length - 12).ToArray());
        _builder.Files.Add("Notes.slmodel", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 });
        MeshTable meshes = _builder.Build().Meshes;

        string[] paths = new string[] { "Missing.slmodel", "Old.slmodel", "Wrong.slmodel", "Short.slmodel", "Notes.slmodel" };
        string?[] problems = new string?[paths.Length];
        for (int index = 0; index < paths.Length; index++)
        {
            Mesh? mesh;
            bool loaded = _builder.Resources.TryLoad<Mesh>(paths[index], out mesh, out problems[index]);
            loaded.Should().BeFalse();
            mesh.Should().BeNull();
        }

        Action load = () => _builder.Resources.Load<Mesh>("Missing.slmodel");

        problems[0].Should().Contain("Missing.slmodel").And.Contain("no such file");
        problems[1].Should().Contain("version 3");
        problems[2].Should().Contain("vertex 3");
        problems[3].Should().Contain("ends");
        problems[4].Should().Contain("not a model file");
        load.Should().Throw<ResourceException>().Where(exception => exception.Path == "Missing.slmodel");
        meshes.Count.Should().Be(0);
    }

    [Fact]
    public void LoadsOrRefusesAnyDamageToItsFileWithoutThrowing()
    {
        ModelFileWriter whole = new ModelFileWriter();
        whole.Morph("Blink");
        whole.Add(Quad, QuadIndices, "Lid");
        ModelFileWriter.Part face = whole.Add(Triangle, TriangleIndices);
        face.Skin = MakeSkin(3, 0, 5, 2);
        face.Method = (int)SkinMethod.Mixed;
        face.Blends = new byte[] { 255, 0, 255 };
        face.MorphStarts = new int[] { 0, 1, 1, 1 };
        face.Deltas.Add(new ModelFileWriter.Delta(0, new Vector3(0, 0.1f, 0)));
        byte[] written = whole.Write();
        _builder.Files.Add("Whole.slmodel", written);
        MeshTable meshes = _builder.Build().Meshes;
        _builder.Resources.Load<Mesh>("Whole.slmodel").Dispose();
        Random random = new Random(20261221);
        for (int round = 0; round < 600; round++)
        {
            byte[] file = (byte[])written.Clone();
            int changes = 1 + random.Next(4);
            for (int change = 0; change < changes; change++)
            {
                file[random.Next(file.Length)] = (byte)random.Next(256);
            }

            string path = "Damaged" + round + ".slmodel";
            _builder.Files.Add(path, file);
            Mesh? mesh;
            string? problem;
            if (_builder.Resources.TryLoad<Mesh>(path, out mesh, out problem))
            {
                mesh!.Dispose();
            }
            else
            {
                problem.Should().Contain(path);
            }
        }

        meshes.Count.Should().Be(0, "every row a damaged file took is given back");
    }

    [Theory]
    [InlineData(0, 2, 1, 2)]
    [InlineData(0, 1, 1, 3)]
    [InlineData(-1, 1, 1, 2)]
    [InlineData(0, 1000000, 1, 2)]
    public void RefusesMorphMovesThatDontStartInOrderWithinTheMoves(int first, int second, int third, int last)
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Morph("Blink");
        ModelFileWriter.Part face = model.Add(Triangle, TriangleIndices);
        face.Skin = MakeSkin(3, 0, 1, 2);
        face.MorphStarts = new int[] { first, second, third, last };
        face.Deltas.Add(new ModelFileWriter.Delta(0, new Vector3(0, 0.1f, 0)));
        face.Deltas.Add(new ModelFileWriter.Delta(0, new Vector3(0.1f, 0, 0)));
        _builder.Files.Add("Face.slmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;

        Mesh? mesh;
        string? problem;
        bool loaded = _builder.Resources.TryLoad<Mesh>("Face.slmodel", out mesh, out problem);

        loaded.Should().BeFalse("a shader walks the moves between a vertex's start and the next one's");
        problem.Should().StartWith("Face.slmodel:").And.Contain("morph moves");
        meshes.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(1, 0.1f, "morph 1")]
    [InlineData(-1, 0.1f, "morph -1")]
    [InlineData(0, float.NaN, "numbers")]
    public void RefusesMorphMovesAShaderCouldNotFollow(int morph, float height, string named)
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Morph("Blink");
        ModelFileWriter.Part face = model.Add(Triangle, TriangleIndices);
        face.MorphStarts = new int[] { 0, 1, 1, 1 };
        face.Deltas.Add(new ModelFileWriter.Delta(morph, new Vector3(0, height, 0)));
        _builder.Files.Add("Face.slmodel", model.Write());
        _builder.Build();

        Mesh? mesh;
        string? problem;
        bool loaded = _builder.Resources.TryLoad<Mesh>("Face.slmodel", out mesh, out problem);

        loaded.Should().BeFalse();
        problem.Should().StartWith("Face.slmodel:").And.Contain(named);
    }

    [Fact]
    public void GivesItsRowAndWhatItMadeBackWhenReadingFailsHalfWay()
    {
        ModelFileWriter model = new ModelFileWriter();
        ModelFileWriter.Part lid = model.Add(Quad, QuadIndices);
        lid.Texture = MakeImage(4, 2);
        ModelFileWriter.Part side = model.Add(Triangle, TriangleIndices);
        side.Texture = MakeImage(2, 2);
        side.Skin = MakeSkin(3, 0, 1, 2);
        _builder.Files.Add("Crate.slmodel", model.Write());
        ModelFileWriter other = new ModelFileWriter();
        other.Add(Quad, QuadIndices);
        _builder.Files.Add("Other.slmodel", other.Write());
        GraphicsManager graphics = _builder.Build();
        _builder.Resources.Load<Mesh>("Other.slmodel");
        Texture taken = MakeTexture(graphics, "Crate.slmodel#1");
        graphics.Device.WaitIdle();
        int before = GraphicsDeviceTestsBuilder.CountObjects(graphics.Device);

        Mesh? mesh;
        string? problem;
        bool loaded = _builder.Resources.TryLoad<Mesh>("Crate.slmodel", out mesh, out problem);
        graphics.Device.WaitIdle();
        int after = GraphicsDeviceTestsBuilder.CountObjects(graphics.Device);
        taken.Dispose();
        Mesh whole = _builder.Resources.Load<Mesh>("Crate.slmodel");

        loaded.Should().BeFalse();
        problem.Should().StartWith("Crate.slmodel:").And.Contain("Crate.slmodel#1");
        after.Should().Be(before, "the first part's painting made before the failure was let go");
        whole.PartCount.Should().Be(2);
        graphics.Meshes.Count.Should().Be(2, "the failed read gave its row back");
        graphics.Textures.Count.Should().Be(2);
    }

    [Fact]
    public void KeepsItsPaintingsWhenTheChangedFileFailsHalfWay()
    {
        ModelFileWriter first = new ModelFileWriter();
        ModelFileWriter.Part lid = first.Add(Quad, QuadIndices);
        lid.Texture = MakeImage(4, 2);
        _builder.Files.Add("Crate.slmodel", first.Write());
        GraphicsManager graphics = _builder.Build();
        Mesh loaded = _builder.Resources.Load<Mesh>("Crate.slmodel");
        TextureHandle painting = graphics.Meshes.GetParts(loaded.Handle)[0].Texture;
        Texture taken = MakeTexture(graphics, "Crate.slmodel#1");

        ModelFileWriter second = new ModelFileWriter();
        ModelFileWriter.Part newLid = second.Add(Quad, QuadIndices);
        newLid.Texture = MakeImage(8, 8);
        ModelFileWriter.Part side = second.Add(Triangle, TriangleIndices);
        side.Texture = MakeImage(2, 2);
        _builder.Files.Add("Crate.slmodel", second.Write());
        _builder.Resources.NotifyChanged("Crate.slmodel");
        _builder.Resources.DeliverChanges();

        ReadOnlySpan<MeshPart> parts = graphics.Meshes.GetParts(loaded.Handle);
        parts.Length.Should().Be(1, "the mesh keeps its last contents");
        parts[0].Texture.Should().Be(painting);
        graphics.Textures.Get(painting)!.Description.Width.Should().Be(4, "the old painting was not let go before the new ones were all made");
        taken.Dispose();
    }

    [Fact]
    public void ReadsAChangedModelAgainBehindTheSameHandle()
    {
        ModelFileWriter first = new ModelFileWriter();
        ModelFileWriter.Part lid = first.Add(Quad, QuadIndices);
        lid.Texture = MakeImage(2, 2);
        _builder.Files.Add("Crate.slmodel", first.Write());
        GraphicsManager graphics = _builder.Build();
        Mesh loaded = _builder.Resources.Load<Mesh>("Crate.slmodel");
        MeshHandle crate = loaded.Handle;
        TextureHandle oldPainting = graphics.Meshes.GetParts(crate)[0].Texture;

        ModelFileWriter second = new ModelFileWriter();
        second.Add(Triangle, TriangleIndices);
        ModelFileWriter.Part painted = second.Add(Quad, QuadIndices);
        painted.Texture = MakeImage(8, 8);
        _builder.Files.Add("Crate.slmodel", second.Write());
        _builder.Resources.NotifyChanged("Crate.slmodel");
        _builder.Resources.DeliverChanges();

        graphics.Meshes.GetPlace(crate).VertexCount.Should().Be(7);
        ReadOnlySpan<MeshPart> parts = graphics.Meshes.GetParts(crate);
        parts.Length.Should().Be(2);
        graphics.Textures.Get(oldPainting).Should().BeNull();
        graphics.Textures.Get(parts[1].Texture)!.Description.Width.Should().Be(8);
        graphics.Textures.Count.Should().Be(1);
        _builder.Resources.Load<Mesh>("Crate.slmodel").Should().BeSameAs(loaded, "the Resource Manager keeps the mesh it was read into again");
        loaded.PartCount.Should().Be(2);
        loaded.Box.Max.Y.Should().Be(3, "the new triangle reaches up to 3");
    }

    [Fact]
    public void KeepsTheLastContentsWhenTheChangedFileIsBroken()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        _builder.Files.Add("Crate.slmodel", model.Write());
        GraphicsManager graphics = _builder.Build();
        Mesh loaded = _builder.Resources.Load<Mesh>("Crate.slmodel");
        MeshHandle crate = loaded.Handle;

        _builder.Files.Add("Crate.slmodel", new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 });
        _builder.Resources.NotifyChanged("Crate.slmodel");
        _builder.Resources.DeliverChanges();

        graphics.Meshes.GetPlace(crate).VertexCount.Should().Be(4);
        graphics.Meshes.GetParts(crate).Length.Should().Be(1);
        _builder.Resources.Load<Mesh>("Crate.slmodel").Should().BeSameAs(loaded);
        loaded.PartCount.Should().Be(1);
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

        Mesh made = meshes.Add("Greybox 12", floor);
        MeshData raised = floor;
        Vector3[] higher = new Vector3[] { new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(0, 1, 1) };
        raised.Positions = higher;
        meshes.Update(made, raised);
        MeshHandle found;
        bool known = meshes.TryFind("Greybox 12", out found);

        known.Should().BeTrue();
        found.Should().Be(made.Handle);
        meshes.GetBox(made.Handle).Min.Y.Should().Be(1);
        meshes.GetLevelParts(made.Handle, 0).ToArray().Should().Equal(0);
        meshes.GetName(made.Handle).Should().Be("Greybox 12");
        made.Name.Should().Be("Greybox 12");
        made.Box.Min.Y.Should().Be(1, "the edit's facts come with the mesh too");
        made.Sphere.Should().Be(meshes.GetBounds(made.Handle));
        made.PartCount.Should().Be(1);
    }

    [Fact]
    public void KeepsManyMeshesInOneBufferAndAnEditApartFromWhatItReplaces()
    {
        MeshTable meshes = _builder.Build().Meshes;
        VertexAttributes up = new VertexAttributes(Vector3.UnitY, Vector2.Zero);
        VertexAttributes[] attributes = new VertexAttributes[] { up, up, up, up };
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, 6, 0, 4) };
        int[] none = Array.Empty<int>();
        MeshData quad = Make(Quad, attributes, parts, none, none, false);
        Mesh first = meshes.Add("First", quad);
        Mesh second = meshes.Add("Second", quad);
        MeshPlace before = meshes.GetPlace(second.Handle);

        meshes.Update(second, quad);

        MeshPlace after = meshes.GetPlace(second.Handle);
        after.Buffer.Should().BeSameAs(meshes.GetPlace(first.Handle).Buffer);
        after.Vertices.Positions.Should().NotBe(before.Vertices.Positions);
        after.Version.Should().NotBe(before.Version, "what was made from the old contents is made again");
    }

    [Fact]
    public void NeverLetsAnOldHandleNameAMeshMadeLater()
    {
        MeshTable meshes = _builder.Build().Meshes;
        VertexAttributes up = new VertexAttributes(Vector3.UnitY, Vector2.Zero);
        VertexAttributes[] attributes = new VertexAttributes[] { up, up, up, up };
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, 6, 0, 4) };
        int[] none = Array.Empty<int>();
        Mesh first = meshes.Add("Spark", Make(Quad, attributes, parts, none, none, false));
        MeshHandle old = first.Handle;
        first.Dispose();

        int named = 0;
        for (int round = 0; round < 300; round++)
        {
            Mesh made = meshes.Add("Spark", Make(Quad, attributes, parts, none, none, false));
            if (meshes.GetName(old) != null)
            {
                named++;
            }

            made.Dispose();
        }

        named.Should().Be(0, "an 8-bit generation comes round to the old one after 255 reuses of its row");
    }

    [Fact]
    public void LeavesAMeshReadFromAFileToItsFile()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        _builder.Files.Add("Crate.slmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;
        Mesh crate = _builder.Resources.Load<Mesh>("Crate.slmodel");
        VertexAttributes up = new VertexAttributes(Vector3.UnitY, Vector2.Zero);
        VertexAttributes[] attributes = new VertexAttributes[] { up, up, up, up };
        MeshPart[] parts = new MeshPart[] { new MeshPart(0, 6, 0, 4) };
        int[] none = Array.Empty<int>();

        Action edit = () => meshes.Update(crate, Make(Quad, attributes, parts, none, none, false));
        Action clash = () => meshes.Add("Crate.slmodel", Make(Quad, attributes, parts, none, none, false));

        edit.Should().Throw<ArgumentException>().WithMessage("*file*");
        clash.Should().Throw<ArgumentException>();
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
    public void ForgetsADisposedMeshAndReadsNothingForIt()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        _builder.Files.Add("Crate.slmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;
        Mesh loaded = _builder.Resources.Load<Mesh>("Crate.slmodel");
        MeshHandle crate = loaded.Handle;

        loaded.Dispose();
        loaded.Dispose();
        Mesh again = _builder.Resources.Load<Mesh>("Crate.slmodel");

        loaded.IsDisposed.Should().BeTrue();
        meshes.GetParts(crate).IsEmpty.Should().BeTrue();
        meshes.GetPlace(crate).Buffer.Should().BeNull();
        meshes.GetPlace(crate).VertexCount.Should().Be(0);
        meshes.GetBounds(crate).Radius.Should().Be(0);
        meshes.GetLevelCount(crate).Should().Be(0);
        meshes.GetName(crate).Should().BeNull();
        meshes.GetParts(MeshHandle.None).IsEmpty.Should().BeTrue();
        again.Should().NotBeSameAs(loaded, "the Resource Manager forgot the disposed mesh and read the file again");
        again.Handle.Should().NotBe(crate);
        again.Handle.Value.Index.Should().NotBe(crate.Value.Index, "a freed row waits behind 1024 others before it is given out again");
        meshes.Count.Should().Be(1);
    }

    [Fact]
    public void FreesAMeshTheResourceManagerUnloads()
    {
        ModelFileWriter model = new ModelFileWriter();
        model.Add(Quad, QuadIndices);
        _builder.Files.Add("Crate.slmodel", model.Write());
        MeshTable meshes = _builder.Build().Meshes;
        Mesh crate = _builder.Resources.Load<Mesh>("Crate.slmodel");

        bool unloaded = _builder.Resources.Unload("Crate.slmodel");

        unloaded.Should().BeTrue();
        crate.IsDisposed.Should().BeTrue();
        meshes.GetParts(crate.Handle).IsEmpty.Should().BeTrue();
        meshes.Count.Should().Be(0);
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

    private static Texture MakeTexture(GraphicsManager graphics, string name)
    {
        TextureDescription description = new TextureDescription(2, 2, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        GpuTexture texture = graphics.Device.CreateTexture(description);
        return graphics.Textures.Add(name, texture);
    }

    private static byte[] MakeImage(int width, int height)
    {
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        byte[] pixels = new byte[description.GetDataSize()];
        return DdsFile.Write(description, pixels);
    }

    private static T[] ReadBack<T>(GraphicsDevice device, GpuBuffer buffer, long start, int count)
        where T : unmanaged
    {
        long size = (long)count * Marshal.SizeOf<T>();
        BufferDescription description = new BufferDescription(size, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(description);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(buffer, ResourceState.CopySource);
        commands.CopyBuffer(buffer, start, readback, 0, size);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        T[] items = new T[count];
        Span<byte> bytes = MemoryMarshal.AsBytes(items.AsSpan());
        readback.Read(bytes);
        return items;
    }
}
