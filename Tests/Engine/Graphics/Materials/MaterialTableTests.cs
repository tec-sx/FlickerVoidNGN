using System.Text.Json;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Resources;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Tests.Materials;

public sealed class MaterialTableTests : IDisposable
{
    private const string Wood = "Engine/Rendering/Materials/Wood.slmat";
    private const string Surface = "Engine/Rendering/Masters/Surface.slmaster";

    private readonly GraphicsManagerTestsBuilder _builder = new GraphicsManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsAStarterMaterialWithItsMaster()
    {
        MaterialTable materials = _builder.Build().Materials;

        Material loaded = _builder.Resources.Load<Material>(Wood);

        MaterialHandle wood = loaded.Handle;
        int master = materials.GetMaster(wood);
        master.Should().NotBe(MaterialTable.NoMaster);
        materials.GetMasterPath(master).Should().Be(Surface);
        materials.GetMasterFile(master).ShadingModel.Should().Be(ShadingModel.Painted);
        materials.GetPlace(wood).Should().NotBe(materials.GetPlace(materials.Default));
        materials.GetFlags(wood).Should().Be(MaterialFlags.None);
        materials.GetName(wood).Should().Be(Wood);
        int tint = Offset(materials, "tint");
        ReadOnlySpan<uint> values = materials.GetValues(wood);
        values.Slice(tint, 3).ToArray().Should().Equal(Bits(0.5f), Bits(0.33f), Bits(0.2f));
        materials.Count.Should().Be(2);
        loaded.Name.Should().Be(Wood);
        loaded.Flags.Should().Be(MaterialFlags.None);
    }

    [Fact]
    public void ReadsTheDefaultForNoMaterial()
    {
        MaterialTable materials = _builder.Build().Materials;

        materials.Default.IsNone.Should().BeFalse();
        materials.GetPlace(MaterialHandle.None).Should().Be(materials.GetPlace(materials.Default));
        materials.GetMaster(materials.Default).Should().Be(MaterialTable.NoMaster);
        materials.GetName(materials.Default).Should().BeNull();
        materials.SceneParameters.Should().NotBeEmpty();
        materials.Count.Should().Be(1);
    }

    [Fact]
    public void GivesTheSameMaterialTheNextTime()
    {
        MaterialTable materials = _builder.Build().Materials;

        Material first = _builder.Resources.Load<Material>(Wood);
        Material second = _builder.Resources.Load<Material>("Engine/Rendering/./Materials/Wood.slmat");
        MaterialHandle found;
        bool known = materials.TryFind(Wood, out found);

        second.Should().BeSameAs(first);
        known.Should().BeTrue();
        found.Should().Be(first.Handle);
        materials.Count.Should().Be(2);
    }

    [Fact]
    public void AMaterialCanBeMadeOfAParentAndAPictureMadeHere()
    {
        _builder.Files.Add("Mine/Red.slmat", """{ "parent": "Engine/Rendering/Materials/Wood.slmat", "parameters": { "tint": [1, 0, 0] } }""");
        GraphicsManager graphics = _builder.Build();
        TextureDescription description = new TextureDescription(1, 1, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        GpuTexture picture = graphics.Device.CreateTexture(description, new byte[] { 1, 2, 3, 4 });
        Texture texture = graphics.Textures.Add("Screens/1", picture);
        MaterialFile file = new MaterialFile { Parent = "Mine/Red.slmat" };
        file.Parameters.Add("texture", JsonElement.Parse("\"Screens/1\""));

        Material made = graphics.Materials.Add("Screens/1.slmat", file);

        ReadOnlySpan<uint> values = graphics.Materials.GetValues(made.Handle);
        values.Slice(Offset(graphics.Materials, "tint"), 3).ToArray().Should().Equal(Bits(1), Bits(0), Bits(0));
        values[Offset(graphics.Materials, "texture")].Should().Be(picture.BindlessIndex);
        int count = graphics.Materials.Count;
        made.Dispose();
        texture.Dispose();
        graphics.Materials.Count.Should().Be(count - 1);
        graphics.Materials.Add("Screens/1.slmat", new MaterialFile()).Handle.Should().NotBe(made.Handle);
    }

    [Fact]
    public void TakesWhatAMaterialLeavesFromItsParents()
    {
        _builder.Files.Add("Mine/Dark Wood.slmat", """{ "parent": "Engine/Rendering/Materials/Wood.slmat", "parameters": { "tint": [0.2, 0.1, 0.05] } }""");
        _builder.Files.Add("Mine/Darker Wood.slmat", """{ "parent": "Mine/Dark Wood.slmat", "parameters": { "specular": 0.1 } }""");
        MaterialTable materials = _builder.Build().Materials;

        MaterialHandle wood = _builder.Resources.Load<Material>(Wood).Handle;
        MaterialHandle darker = _builder.Resources.Load<Material>("Mine/Darker Wood.slmat").Handle;

        int tint = Offset(materials, "tint");
        int specular = Offset(materials, "specular");
        int glossiness = Offset(materials, "glossiness");
        ReadOnlySpan<uint> values = materials.GetValues(darker);
        values.Slice(tint, 3).ToArray().Should().Equal(Bits(0.2f), Bits(0.1f), Bits(0.05f));
        values[specular].Should().Be(Bits(0.1f));
        values[glossiness].Should().Be(Bits(0.45f), "Wood sets it and neither child does");
        values.Length.Should().Be(materials.GetValues(wood).Length);
        materials.GetMaster(darker).Should().Be(materials.GetMaster(wood));
        materials.MasterCount.Should().Be(1);
        materials.Count.Should().Be(4, "the default, Wood, Dark Wood as Darker Wood's parent, and Darker Wood");
    }

    [Fact]
    public void GivesANumberFromTheMaterialItsParentOrTheDefault()
    {
        _builder.Files.Add("Mine/Skin.slmat", """{ "parent": "Engine/Rendering/Masters/Skin.slmaster", "parameters": { "scatterWidth": 0.25, "glossiness": 0.75 } }""");
        _builder.Files.Add("Mine/Child.slmat", """{ "parent": "Mine/Skin.slmat" }""");
        _builder.Files.Add("Mine/Plain.slmat", """{ "parent": "Engine/Rendering/Masters/Skin.slmaster" }""");
        MaterialTable materials = _builder.Build().Materials;

        Material child = _builder.Resources.Load<Material>("Mine/Child.slmat");
        Material plain = _builder.Resources.Load<Material>("Mine/Plain.slmat");

        materials.GetNumber(child, "scatterWidth").Should().Be(0.25f, "its master declares it");
        materials.GetNumber(child, "glossiness").Should().Be(0.75f, "the scene shader declares it for all");
        materials.GetNumber(plain, "scatterWidth").Should().BeGreaterThan(0);
        materials.GetNumber(child, "noSuchNumber").Should().Be(0);
        materials.GetNumber(child, "tint").Should().Be(0, "a colour is no number");
    }

    [Fact]
    public void GivesThePictureAMaterialOrItsParentNames()
    {
        _builder.Files.Add("Wall.dds", MakeTexture(8, 4));
        _builder.Files.Add("Wall.slmat", """{ "parameters": { "texture": "Wall.png" } }""");
        _builder.Files.Add("Damp Wall.slmat", """{ "parent": "Wall.slmat" }""");
        _builder.Files.Add("Bare.slmat", """{ "parameters": { } }""");
        MaterialTable materials = _builder.Build().Materials;

        Texture? picture = materials.GetTexture(_builder.Resources.Load<Material>("Damp Wall.slmat"), "texture");

        picture.Should().BeSameAs(_builder.Resources.Load<Texture>("Wall.dds"));
        picture!.Width.Should().Be(8);
        materials.GetTexture(_builder.Resources.Load<Material>("Bare.slmat"), "texture").Should().BeNull();
        materials.GetTexture(_builder.Resources.Load<Material>("Wall.slmat"), "noSuchPicture").Should().BeNull();
    }

    [Fact]
    public void FlagsWhatThePassesDrawApart()
    {
        MaterialTable materials = _builder.Build().Materials;

        Material wood = _builder.Resources.Load<Material>(Wood);
        Material leaves = _builder.Resources.Load<Material>("Engine/Rendering/Materials/Leaves.slmat");
        Material window = _builder.Resources.Load<Material>("Engine/Rendering/Materials/Dirty Window.slmat");

        materials.GetFlags(wood.Handle).Should().Be(MaterialFlags.None);
        materials.GetFlags(leaves.Handle).Should().HaveFlag(MaterialFlags.Cutout);
        materials.GetFlags(window.Handle).Should().Be(MaterialFlags.Transparent | MaterialFlags.TwoSided);
        leaves.Flags.Should().HaveFlag(MaterialFlags.Cutout);
        window.Flags.Should().Be(MaterialFlags.Transparent | MaterialFlags.TwoSided);
        materials.MasterCount.Should().Be(3);
        materials.GetMasterFile(materials.GetMaster(window.Handle)).EntryPoint.Should().Be(MasterFile.TransparentEntryPoint);
    }

    [Theory]
    [InlineData("""{ "parameters": { "texture": "Wall.png", "parallax": 0.5 } }""", MaterialFlags.Deep, 0.5f)]
    [InlineData("""{ "parameters": { "texture": "Wall.png" } }""", MaterialFlags.None, 0)]
    [InlineData("""{ "parameters": { "texture": "Flat.png", "parallax": 0.5 } }""", MaterialFlags.None, 0)]
    [InlineData("""{ "parameters": { "parallax": 0.5 } }""", MaterialFlags.None, 0)]
    [InlineData("""{ "parameters": { "texture": "Wall.png", "parallax": 0.5, "reliefDepth": 0 } }""", MaterialFlags.None, 0)]
    [InlineData("""{ "parameters": { "texture": "Wall.png", "parallax": 0.5, "cutoff": 0.5 } }""", MaterialFlags.Cutout, 0)]
    [InlineData("""{ "parent": "Engine/Rendering/Masters/Glass.slmaster", "parameters": { "texture": "Wall.png", "parallax": 0.5 } }""", MaterialFlags.Transparent | MaterialFlags.TwoSided, 0)]
    public void HasDepthWhereItsPictureHasAReliefAndItIsNoCutoutNorSeenFromBehind(string file, MaterialFlags flags, float parallax)
    {
        _builder.Files.Add("Wall.dds", MakeTexture(2, 2));
        _builder.Files.Add("Wall.relief.dds", MakeTexture(2, 2));
        _builder.Files.Add("Flat.dds", MakeTexture(2, 2));
        _builder.Files.Add("Deep.slmat", file);
        MaterialTable materials = _builder.Build().Materials;

        MaterialHandle deep = _builder.Resources.Load<Material>("Deep.slmat").Handle;

        materials.GetFlags(deep).Should().Be(flags);
        materials.GetValues(deep)[Offset(materials, "parallax")].Should().Be(Bits(parallax), "shaders see depth where the value is above 0");
    }

    [Fact]
    public void TellsWhyAMaterialCannotBeLoaded()
    {
        _builder.Files.Add("Loop A.slmat", """{ "parent": "Loop B.slmat" }""");
        _builder.Files.Add("Loop B.slmat", """{ "parent": "Loop A.slmat" }""");
        _builder.Files.Add("Shiny.slmat", """{ "parent": "Engine/Rendering/Masters/Surface.slmaster", "parameters": { "shine": 1 } }""");
        _builder.Files.Add("Lost.slmat", """{ "parent": "Nowhere.slmaster" }""");
        MaterialTable materials = _builder.Build().Materials;

        List<string?> problems = new List<string?>();
        List<bool> loaded = new List<bool>();
        string[] paths = new string[] { "Missing.slmat", "Loop A.slmat", "Shiny.slmat", "Lost.slmat" };
        for (int index = 0; index < paths.Length; index++)
        {
            Material? material;
            string? problem;
            bool found = _builder.Resources.TryLoad<Material>(paths[index], out material, out problem);
            loaded.Add(found);
            problems.Add(problem);
            material.Should().BeNull();
        }

        Action load = () => _builder.Resources.Load<Material>("Missing.slmat");

        loaded.Should().AllSatisfy(found => found.Should().BeFalse());
        problems[0].Should().Contain("Missing.slmat");
        problems[1].Should().Contain("come back to");
        problems[2].Should().Contain("'shine'");
        problems[3].Should().Contain("Nowhere.slmaster");
        load.Should().Throw<ResourceException>();
        materials.Count.Should().Be(1);
    }

    [Theory]
    [InlineData("""{ "parameters": { "tint": ["a", 1, 2] } }""", "'tint'")]
    [InlineData("""{ "parameters": { "tint": [true, 0, 0] } }""", "'tint'")]
    [InlineData("""{ "parameters": { "tint": [1, 1e60, 1] } }""", "'tint'")]
    [InlineData("""{ "parameters": { "wrap": 1e60 } }""", "'wrap'")]
    [InlineData("""{ "parameters": { "wrap": -1e60 } }""", "'wrap'")]
    [InlineData("""{ "parameters": { "wrap": "half" } }""", "'wrap'")]
    [InlineData("""{ "parameters": { "wrap": { "value": 1 } } }""", "'wrap'")]
    public void RefusesAValueOfTheWrongKindOrOneThatIsNoNumberAFloatHolds(string file, string named)
    {
        _builder.Files.Add("Odd.slmat", file);
        MaterialTable materials = _builder.Build().Materials;

        Material? material;
        string? problem;
        bool loaded = _builder.Resources.TryLoad<Material>("Odd.slmat", out material, out problem);

        loaded.Should().BeFalse();
        material.Should().BeNull();
        problem.Should().StartWith("Odd.slmat:").And.Contain(named);
        materials.Count.Should().Be(1, "only the default is in the table");
    }

    [Fact]
    public void KeepsItsLastValuesWhenItsChangedFileHoldsAValueOfTheWrongKind()
    {
        _builder.Files.Add("Wall.slmat", """{ "parameters": { "wrap": 0.25 } }""");
        MaterialTable materials = _builder.Build().Materials;
        Material wall = _builder.Resources.Load<Material>("Wall.slmat");
        uint[] before = materials.GetValues(wall.Handle).ToArray();

        _builder.Files.Add("Wall.slmat", """{ "parameters": { "wrap": [true] } }""");
        _builder.Resources.NotifyChanged("Wall.slmat");
        _builder.Resources.DeliverChanges();

        materials.GetValues(wall.Handle).ToArray().Should().Equal(before);
    }

    [Fact]
    public void PacksAMaterialAgainWhenAParentChanges()
    {
        _builder.Files.Add("Base.slmat", """{ "parent": "Engine/Rendering/Masters/Surface.slmaster", "parameters": { "tint": [1, 0, 0] } }""");
        _builder.Files.Add("Child.slmat", """{ "parent": "Base.slmat" }""");
        GraphicsManager graphics = _builder.Build();
        Material loaded = _builder.Resources.Load<Material>("Child.slmat");
        MaterialHandle child = loaded.Handle;

        _builder.Files.Change("Base.slmat", """{ "parent": "Engine/Rendering/Masters/Surface.slmaster", "parameters": { "tint": [0, 1, 0] } }""");
        _builder.Resources.NotifyChanged("Base.slmat");
        _builder.Resources.DeliverChanges();

        int tint = Offset(graphics.Materials, "tint");
        graphics.Materials.GetValues(child).Slice(tint, 3).ToArray().Should().Equal(0, Bits(1), 0);
        graphics.Materials.GetName(child).Should().Be("Child.slmat");
        _builder.Resources.Load<Material>("Child.slmat").Should().BeSameAs(loaded);
    }

    [Fact]
    public void PacksAMaterialAgainBehindTheSameHandleWhenItsFileChanges()
    {
        _builder.Files.Add("Shiny.slmat", """{ "parent": "Engine/Rendering/Masters/Surface.slmaster", "parameters": { "tint": [1, 0, 0] } }""");
        _builder.Files.Add("Shinier.slmat", """{ "parent": "Shiny.slmat" }""");
        GraphicsManager graphics = _builder.Build();
        Material shiny = _builder.Resources.Load<Material>("Shiny.slmat");
        Material shinier = _builder.Resources.Load<Material>("Shinier.slmat");

        _builder.Files.Change("Shiny.slmat", """{ "parent": "Engine/Rendering/Masters/Surface.slmaster", "parameters": { "tint": [0, 0, 1] } }""");
        _builder.Resources.NotifyChanged("Shiny.slmat");
        _builder.Resources.DeliverChanges();

        int tint = Offset(graphics.Materials, "tint");
        graphics.Materials.GetValues(shiny.Handle).Slice(tint, 3).ToArray().Should().Equal(0, 0, Bits(1));
        graphics.Materials.GetValues(shinier.Handle).Slice(tint, 3).ToArray().Should().Equal(0, 0, Bits(1));
        _builder.Resources.Load<Material>("Shiny.slmat").Should().BeSameAs(shiny);
    }

    [Fact]
    public void PacksTheReliefWhereTheBuildMadeOne()
    {
        _builder.Files.Add("Wall.dds", MakeTexture(2, 2));
        _builder.Files.Add("Wall.relief.dds", MakeTexture(2, 2));
        _builder.Files.Add("Walled.slmat", """{ "parameters": { "texture": "Wall.png" } }""");
        GraphicsManager graphics = _builder.Build();

        Material walled = _builder.Resources.Load<Material>("Walled.slmat");

        Texture wall = _builder.Resources.Load<Texture>("Wall.dds");
        Texture relief = _builder.Resources.Load<Texture>("Wall.relief.dds");
        int texture = Offset(graphics.Materials, "texture");
        ReadOnlySpan<uint> values = graphics.Materials.GetValues(walled.Handle);
        values[texture].Should().Be(graphics.Textures.GetIndex(wall.Handle));
        values[texture + 1].Should().Be(graphics.Textures.GetIndex(relief.Handle));
        graphics.Textures.Count.Should().Be(2);
    }

    [Fact]
    public void PacksAMaterialAgainWhenItsTextureChanges()
    {
        _builder.Files.Add("Paper.dds", MakeTexture(2, 2));
        _builder.Files.Add("Papered.slmat", """{ "parameters": { "texture": "Paper.png" } }""");
        GraphicsManager graphics = _builder.Build();
        MaterialHandle papered = _builder.Resources.Load<Material>("Papered.slmat").Handle;
        TextureHandle paper = _builder.Resources.Load<Texture>("Paper.dds").Handle;
        int texture = Offset(graphics.Materials, "texture");
        uint before = graphics.Materials.GetValues(papered)[texture];

        _builder.Files.Add("Paper.dds", MakeTexture(8, 4));
        _builder.Resources.NotifyChanged("Paper.dds");
        _builder.Resources.DeliverChanges();

        before.Should().NotBe(MaterialLayout.NoTexture);
        ReadOnlySpan<uint> values = graphics.Materials.GetValues(papered);
        values[texture].Should().Be(graphics.Textures.GetIndex(paper));
        values[texture + 1].Should().Be(MaterialLayout.NoTexture, "the build made no relief for it");
        graphics.Materials.GetMaster(papered).Should().Be(MaterialTable.NoMaster);
    }

    [Fact]
    public void LeavesItsTexturesToTheResourceManagerAndForgetsTheirChangesOnceDisposed()
    {
        _builder.Files.Add("Paper.dds", MakeTexture(2, 2));
        _builder.Files.Add("Papered.slmat", """{ "parameters": { "texture": "Paper.png" } }""");
        GraphicsManager graphics = _builder.Build();
        Material papered = _builder.Resources.Load<Material>("Papered.slmat");
        Texture paper = _builder.Resources.Load<Texture>("Paper.dds");

        papered.Dispose();
        _builder.Files.Add("Paper.dds", MakeTexture(8, 4));
        _builder.Resources.NotifyChanged("Paper.dds");
        _builder.Resources.DeliverChanges();

        paper.IsDisposed.Should().BeFalse("a texture is shared by every material that names it");
        _builder.Resources.Load<Texture>("Paper.dds").Should().BeSameAs(paper);
        graphics.Materials.Count.Should().Be(1, "the disposed material is not packed again for its texture");
    }

    [Fact]
    public void TellsThePassesWhenAMastersShaderChanges()
    {
        GraphicsManager graphics = _builder.Build();
        MaterialHandle wood = _builder.Resources.Load<Material>(Wood).Handle;
        int master = graphics.Materials.GetMaster(wood);
        int version = graphics.Materials.GetMasterVersion(master);

        _builder.Resources.NotifyChanged("Engine/Rendering/Masters/Surface.GeometryMain.spv");
        _builder.Resources.DeliverChanges();
        int afterPlain = graphics.Materials.GetMasterVersion(master);
        _builder.Resources.NotifyChanged("Engine/Rendering/Masters/SurfaceLaid.GeometryMain.spv");
        _builder.Resources.DeliverChanges();

        afterPlain.Should().Be(version + 1);
        graphics.Materials.GetMasterVersion(master).Should().Be(version + 2, "a master has two shaders");
    }

    [Fact]
    public void ForgetsADisposedMaterialAndReadsTheDefaultForIt()
    {
        MaterialTable materials = _builder.Build().Materials;
        Material loaded = _builder.Resources.Load<Material>(Wood);
        MaterialHandle wood = loaded.Handle;

        loaded.Dispose();
        loaded.Dispose();
        Material again = _builder.Resources.Load<Material>(Wood);

        loaded.IsDisposed.Should().BeTrue();
        materials.GetPlace(wood).Should().Be(materials.GetPlace(materials.Default));
        materials.GetName(wood).Should().BeNull();
        again.Should().NotBeSameAs(loaded);
        again.Handle.Should().NotBe(wood);
        again.Handle.Value.Index.Should().NotBe(wood.Value.Index, "a freed row waits behind 1024 others before it is given out again");
        materials.GetName(again.Handle).Should().Be(Wood);
    }

    [Fact]
    public void KeepsAMaterialsPlaceWhenItIsReadAgainAndGivesAFreedOneToTheNext()
    {
        _builder.Files.Add("Red.slmat", """{ "parameters": { "tint": [1, 0, 0] } }""");
        _builder.Files.Add("Green.slmat", """{ "parameters": { "tint": [0, 1, 0] } }""");
        _builder.Files.Add("Blue.slmat", """{ "parameters": { "tint": [0, 0, 1] } }""");
        MaterialTable materials = _builder.Build().Materials;
        Material red = _builder.Resources.Load<Material>("Red.slmat");
        Material green = _builder.Resources.Load<Material>("Green.slmat");
        uint redPlace = materials.GetPlace(red.Handle);
        uint greenPlace = materials.GetPlace(green.Handle);

        _builder.Files.Add("Green.slmat", """{ "parameters": { "tint": [0, 0.5, 0] } }""");
        _builder.Resources.NotifyChanged("Green.slmat");
        _builder.Resources.DeliverChanges();
        red.Dispose();
        Material blue = _builder.Resources.Load<Material>("Blue.slmat");

        greenPlace.Should().NotBe(redPlace);
        materials.GetPlace(green.Handle).Should().Be(greenPlace);
        materials.GetPlace(blue.Handle).Should().Be(redPlace);
    }

    [Fact]
    public void FreesAMaterialTheResourceManagerUnloads()
    {
        MaterialTable materials = _builder.Build().Materials;
        Material wood = _builder.Resources.Load<Material>(Wood);

        bool unloaded = _builder.Resources.Unload(Wood);

        unloaded.Should().BeTrue();
        wood.IsDisposed.Should().BeTrue();
        materials.GetPlace(wood.Handle).Should().Be(materials.GetPlace(materials.Default));
        materials.Count.Should().Be(1);
    }

    private static int Offset(MaterialTable materials, string name)
    {
        int offset = 0;
        IReadOnlyList<ShaderParameter> parameters = materials.SceneParameters;
        for (int index = 0; index < parameters.Count; index++)
        {
            if (parameters[index].Name == name)
            {
                return offset;
            }

            offset += parameters[index].Components;
        }

        throw new ArgumentException("The scene shader declares no " + name + ".", nameof(name));
    }

    private static uint Bits(float value)
    {
        return BitConverter.SingleToUInt32Bits(value);
    }

    private static byte[] MakeTexture(int width, int height)
    {
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        byte[] pixels = new byte[description.GetDataSize()];
        return DdsFile.Write(description, pixels);
    }
}
