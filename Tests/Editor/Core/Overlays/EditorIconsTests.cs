using System.Numerics;

using Entity = Straylight.Editor.Game.SceneEntity;

using Straylight.Editor.Core.Overlays;

namespace Straylight.Editor.Core.Tests.Overlays;

public sealed class EditorIconsTests : IDisposable
{
    private const int Width = EditorIconsTestsBuilder.Width;
    private const int Height = EditorIconsTestsBuilder.Height;

    private readonly EditorIconsTestsBuilder _builder = new();
    private readonly EditorIcons _icons = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ShowsPointLightsAsBulbsInTheirColour()
    {
        Vector3 color = new(1, 0.5f, 0.25f);
        Entity light = _builder.AddPointLight(new Vector3(1, 2, 3), color);

        _icons.Collect(_builder.World, null);

        _icons.Icons.Should().ContainSingle().Which.Should().Be(new IconInstance(light, new Vector3(1, 2, 3), EditorIcon.PointLight, new Vector4(color, 1)));
    }

    [Fact]
    public void ShowsEachKindOfEntityWithAnIconByItsOwnIcon()
    {
        _builder.AddSpotLight(Vector3.Zero);
        _builder.AddCamera(Vector3.One);
        _builder.AddIrradianceVolume(Vector3.UnitY);

        _icons.Collect(_builder.World, null);

        EditorIcon[] shown = [.. _icons.Icons.Select(static icon => icon.Icon)];
        shown.Should().BeEquivalentTo([EditorIcon.SpotLight, EditorIcon.Camera, EditorIcon.IrradianceVolume]);
    }

    [Fact]
    public void ShowsVolumesByWhatReadsThem()
    {
        _builder.AddVolume(new Vector3(-2, 0, 0), "fog");
        _builder.AddVolume(new Vector3(-1, 0, 0), "indoor");
        _builder.AddVolume(new Vector3(1, 0, 0), "trigger");
        _builder.AddVolume(new Vector3(2, 0, 0), string.Empty);

        _icons.Collect(_builder.World, null);

        List<EditorIcon> shown = new List<EditorIcon>();
        foreach (IconInstance icon in _icons.Icons)
        {
            shown.Add(icon.Icon);
        }

        shown.Should().Equal(EditorIcon.Fog, EditorIcon.Indoor, EditorIcon.Trigger, EditorIcon.Volume);
    }

    [Fact]
    public void ShowsTheIconOfTheFirstComponentThatNamesOne()
    {
        _builder.AddWith(new Vector3(-1, 0, 0), "spotLight", "camera");
        _builder.AddWith(new Vector3(1, 0, 0), "camera", "spotLight");

        _icons.Collect(_builder.World, null);

        List<EditorIcon> shown = new List<EditorIcon>();
        foreach (IconInstance icon in _icons.Icons)
        {
            shown.Add(icon.Icon);
        }

        shown.Should().Equal(EditorIcon.SpotLight, EditorIcon.Camera);
    }

    [Fact]
    public void KeepsALightsIconOnADrawnEntityButNoOtherIcon()
    {
        Entity lamp = _builder.AddMeshWith(new Vector3(1, 0, 0), "pointLight");
        _builder.AddMeshWith(new Vector3(-1, 0, 0), "camera");

        _icons.Collect(_builder.World, null);

        IconInstance icon = _icons.Icons.Should().ContainSingle("a drawn entity shows only a light's icon").Subject;
        icon.Entity.Should().Be(lamp);
        icon.Icon.Should().Be(EditorIcon.PointLight);
    }

    [Fact]
    public void ShowsAStampOnlyForADecalThatHangsOnNothing()
    {
        Entity wall = _builder.AddMesh(new Vector3(-1, 0, 0));
        Entity poster = _builder.AddVolume(new Vector3(-1, 0, 0), "decal");
        _builder.World.SetParent(poster, wall);
        Entity loose = _builder.AddVolume(new Vector3(1, 0, 0), "decal");
        _builder.World.ShowChanges();

        _icons.Collect(_builder.World, null);

        IconInstance icon = _icons.Icons.Should().ContainSingle("the other is seen on what it hangs on").Subject;
        icon.Entity.Should().Be(loose);
        icon.Icon.Should().Be(EditorIcon.Decal);
    }

    [Fact]
    public void ShowsCameraCuesByACueIconAtTheirArea()
    {
        Entity cue = _builder.AddCameraCue(new Vector3(2, 0, 0));

        _icons.Collect(_builder.World, null);

        IconInstance icon = _icons.Icons.Should().ContainSingle().Subject;
        icon.Entity.Should().Be(cue);
        icon.Icon.Should().Be(EditorIcon.CameraCue);
        icon.Position.Should().Be(new Vector3(2, 0, 0));
    }

    [Fact]
    public void ShowsTheSelectedIconInTheSelectionColour()
    {
        Entity light = _builder.AddPointLight(Vector3.Zero, Vector3.One);

        _icons.Collect(_builder.World, light);

        _icons.Icons[0].Color.Should().Be(EditorIcons.SelectedColor);
    }

    [Fact]
    public void FindsTheIconUnderTheMouse()
    {
        Entity light = _builder.AddPointLight(new Vector3(1, 0, 0), Vector3.One);
        _builder.AddPointLight(new Vector3(-1, 0, 0), Vector3.One);
        _icons.Collect(_builder.World, null);
        Vector2 pixel = _builder.Camera.Project(new Vector3(1, 0, 0), Width, Height);
        Vector2 nearEdge = pixel + new Vector2((EditorIcons.SizePixels / 2) - 2, 0);

        Entity? hit = _icons.HitTest(_builder.Camera, nearEdge, Width, Height);

        hit.Should().Be(light);
    }

    [Fact]
    public void FindsNoIconAwayFromThem()
    {
        _builder.AddPointLight(Vector3.Zero, Vector3.One);
        _icons.Collect(_builder.World, null);
        Vector2 pixel = _builder.Camera.Project(Vector3.Zero, Width, Height);
        Vector2 outside = pixel + new Vector2(EditorIcons.SizePixels, 0);

        Entity? hit = _icons.HitTest(_builder.Camera, outside, Width, Height);

        hit.Should().BeNull();
    }

    [Fact]
    public void FindsTheNearestOfOverlappingIcons()
    {
        Vector3 toCamera = Vector3.Normalize(_builder.Camera.Position);
        _builder.AddPointLight(Vector3.Zero, Vector3.One);
        Entity near = _builder.AddPointLight(toCamera, Vector3.One);
        _icons.Collect(_builder.World, null);
        Vector2 pixel = _builder.Camera.Project(Vector3.Zero, Width, Height);

        Entity? hit = _icons.HitTest(_builder.Camera, pixel, Width, Height);

        hit.Should().Be(near);
    }

    [Fact]
    public void ShowsAnEntityTheGameDrawsNothingForAndNoIconShowsByADiamond()
    {
        Entity empty = _builder.AddEmpty(new Vector3(0, 2, 0));
        _builder.AddMesh(new Vector3(3, 0, 0));
        _builder.AddCamera(Vector3.One);

        _icons.Collect(_builder.World, null);

        IconInstance[] diamonds = [.. _icons.Icons.Where(static icon => icon.Icon == EditorIcon.Diamond)];
        diamonds.Should().ContainSingle().Which.Entity.Should().Be(empty, "the mesh is drawn and the camera has its own icon");
    }
}
