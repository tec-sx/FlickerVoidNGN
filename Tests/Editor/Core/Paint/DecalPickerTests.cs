using System;
using System.Numerics;

using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Volumes;

using SceneEntity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Paint;

public sealed class DecalPickerTests : IDisposable
{
    private const string Yard = "Scenes/Yard.slscene";

    // Six metres wide, four high and half a metre thick, its front at z 0.25.
    private const string Wall = "{ \"id\": \"0000000000000001\", \"name\": \"Wall\", \"transform\": { \"position\": [0, 0, 0] }, \"solid\": { \"box\": [6, 4, 0.5] } }";
    private const string Poster = "{ \"id\": \"0000000000000002\", \"name\": \"Poster\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [0, 2, 0.25] }, \"volume\": { \"size\": [1, 1, 0.3] }, \"decal\": {} }";
    private const string Stain = "{ \"id\": \"0000000000000003\", \"name\": \"Stain\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [0.5, 2, 0.25] }, \"volume\": { \"size\": [2, 2, 0.3] }, \"decal\": {} }";
    private const string Soot = "{ \"id\": \"0000000000000004\", \"name\": \"Soot\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [0.5, 2, 0.25] }, \"volume\": { \"size\": [2, 2, 0.3] }, \"decal\": { \"order\": -1 } }";

    // All three lie here, and only the two large ones there.
    private static readonly Vector3 All = new Vector3(0.25f, 2, 5);
    private static readonly Vector3 Large = new Vector3(1.2f, 2, 5);

    private readonly EditorSceneTestsBuilder _builder = new EditorSceneTestsBuilder();

    [Fact]
    public void TheTopmostIsPickedAndFromOneSelectedTheNextBeneathIt()
    {
        DecalPicker picker = Open(Soot + ", " + Poster + ", " + Stain + ", " + Wall);

        Pick(picker, All, string.Empty, true).Should().Be("Stain", "it was added after the poster");
        Pick(picker, All, "Stain", true).Should().Be("Poster");
        Pick(picker, All, "Poster", true).Should().Be("Soot", "its order is the lowest");
        Pick(picker, All, "Soot", true).Should().BeEmpty("then comes what they lie on");
        Pick(picker, All, "Wall", true).Should().Be("Stain");
        Pick(picker, Large, "Stain", true).Should().Be("Soot", "the poster doesn't reach there");
        Pick(picker, Large, "Poster", true).Should().Be("Stain");
    }

    [Fact]
    public void OneSelectedStaysWhereItLiesUnlessThePickGoesOn()
    {
        DecalPicker picker = Open(Soot + ", " + Poster + ", " + Stain + ", " + Wall);

        Pick(picker, All, "Poster", false).Should().Be("Poster");
        Pick(picker, All, "Soot", false).Should().Be("Soot");
        Pick(picker, Large, "Poster", false).Should().Be("Stain");
    }

    [Fact]
    public void OneIsPickedOnlyWhereItLiesOnWhatIsSeen()
    {
        const string Loose = "{ \"id\": \"0000000000000005\", \"name\": \"Loose\", \"transform\": { \"position\": [-2, 2, 1] }, \"volume\": { \"size\": [1, 1, 0.3] }, \"decal\": {} }";
        DecalPicker picker = Open(Poster + ", " + Loose + ", " + Wall);

        Pick(picker, new Vector3(0.49f, 2.49f, 5), string.Empty, true).Should().Be("Poster");
        Pick(picker, new Vector3(0.51f, 2, 5), string.Empty, true).Should().BeEmpty("it ends there");
        Pick(picker, new Vector3(-2, 2, 5), string.Empty, true).Should().BeEmpty("it hangs in the air before the wall");
        Pick(picker, new Vector3(0, 2, 5), new Vector3(0, 1, 0), string.Empty, true).Should().BeEmpty("nothing is there");
        Pick(picker, new Vector3(0, 2, -5), Vector3.UnitZ, string.Empty, true).Should().BeEmpty("it is on the wall's other side");
    }

    [Fact]
    public void OneIsNotPickedOnWhatTurnsAwayFromIt()
    {
        // Its box reaches round the wall's end, whose narrow side it doesn't lie on.
        const string Edge = "{ \"id\": \"0000000000000005\", \"name\": \"Edge\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [3, 2, 0.25] }, \"volume\": { \"size\": [1, 1, 0.3] }, \"decal\": {} }";
        DecalPicker picker = Open(Edge + ", " + Wall);

        Pick(picker, new Vector3(2.8f, 2, 5), string.Empty, true).Should().Be("Edge");
        Pick(picker, new Vector3(5, 2, 0.2f), -Vector3.UnitX, string.Empty, true).Should().BeEmpty();
    }

    [Fact]
    public void OneIsNotPickedOnWhatMovesWithoutIt()
    {
        const string Crate = "{ \"id\": \"0000000000000005\", \"name\": \"Crate\", \"transform\": { \"position\": [0, 1.5, 0.35] }, \"solid\": { \"box\": [0.4, 0.4, 0.2] } }";
        DecalPicker picker = Open(Poster + ", " + Crate + ", " + Wall);
        Vector3 overCrate = new Vector3(0, 1.7f, 5);

        string onBoth = Pick(picker, overCrate, string.Empty, true);
        Entity crate = Find("Crate");
        _builder.Scene.Game.Transforms.SetCarrier(crate, CarrierReason.Code, true);
        _builder.Scene.Game.RunFrame();

        onBoth.Should().BeEmpty("the crate's front is further out than the poster's box");
        _builder.Scene.Game.Transforms.SetWorld(crate, new Vector3(0, 1.5f, 0.25f), Quaternion.Identity);
        _builder.Scene.Game.RunFrame();
        Pick(picker, overCrate, string.Empty, true).Should().BeEmpty("the crate moves by itself");
        _builder.Scene.Game.Transforms.SetCarrier(crate, CarrierReason.Code, false);
        _builder.Scene.Game.RunFrame();
        Pick(picker, overCrate, string.Empty, true).Should().Be("Poster");
    }

    [Fact]
    public void OneThatIsHiddenOrNotTheScenesOwnIsPassedOver()
    {
        DecalPicker picker = Open(Poster + ", " + Stain + ", " + Wall);
        EditorScene scene = _builder.Scene;
        Entity splash = scene.Game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = new Vector3(0, 2, 0.25f);
        scene.Game.Transforms.Add(splash, in place, Find("Wall"));
        DecalDescription decal = new DecalDescription(null, new Vector3(3, 3, 0.3f));
        scene.Game.Graphics!.Decals.Add(splash, in decal);
        scene.Game.RunFrame();

        string before = Pick(picker, All, string.Empty, true);
        scene.SetHidden(new SceneEntity[] { scene.Find("Stain")! }, true);
        scene.ShowChanges();
        scene.Game.RunFrame();

        before.Should().Be("Stain", "the game made what lies over it");
        Pick(picker, All, string.Empty, true).Should().Be("Poster");
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private string Pick(DecalPicker picker, Vector3 from, string selected, bool goesOn)
    {
        return Pick(picker, from, -Vector3.UnitZ, selected, goesOn);
    }

    private string Pick(DecalPicker picker, Vector3 from, Vector3 way, string selected, bool goesOn)
    {
        Ray ray = new Ray(from, way);
        SceneEntity? held = selected.Length > 0 ? _builder.Scene.Find(selected) : null;
        SceneEntity? picked = picker.Pick(in ray, held, goesOn);
        return picked is null ? string.Empty : picked.Name;
    }

    private DecalPicker Open(string entities)
    {
        EditorScene scene = _builder.Open(Yard, entities);
        scene.ShowChanges();
        scene.Game.RunFrame();
        SurfacePicker surfaces = new SurfacePicker(scene);
        return new DecalPicker(scene, surfaces);
    }

    private Entity Find(string name)
    {
        SceneEntity entity = _builder.Scene.Find(name)!;
        EntityId id = EntityId.Parse(entity.Id);
        return _builder.Scene.Game.Names.Find(id);
    }
}
