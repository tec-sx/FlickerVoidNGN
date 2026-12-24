using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Rules;
using static Straylight.Extensions.Foliage.Tests.Placing.FoliageTableTestsBuilder;

namespace Straylight.Extensions.Foliage.Tests.Placing;

public sealed class FoliageTableTests : IDisposable
{
    private readonly FoliageTableTestsBuilder _builder = new FoliageTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void APlantStandsWhereItsEntityDoesAndGoesWithIt()
    {
        FoliageTable table = _builder.Build();
        Entity oak = _builder.AddPlant(Oak, new Vector3(3, 0, 4));
        _builder.Run(1);

        PlantHit hit;
        table.TryGetNearest(new Vector3(3, 0, 5), 2, Tag.None, false, out hit).Should().BeTrue();
        hit.Position.Should().Be(new Vector3(3, 0, 4));
        hit.Species.Should().Be(_builder.Game.Tags.Get("Plant.Tree.Oak"));
        hit.Height.Should().BeApproximately(9, 1e-3f);
        table.Changes.Length.Should().Be(1);

        Transform moved = Transform.Identity;
        moved.Position = new Vector3(100, 0, 4);
        _builder.Game.Transforms.SetLocal(oak, in moved);
        _builder.Run(2);
        table.TryGet(hit.Plant, out _).Should().BeFalse();
        table.TryGetNearest(new Vector3(100, 0, 4), 1, Tag.None, false, out hit).Should().BeTrue();

        _builder.Game.Entities.Destroy(oak);
        _builder.Run(2);
        table.Count.Should().Be(0);
    }

    [Theory]
    [InlineData("[[0, 0], [30, 4]]")]
    [InlineData("[[0, 0], [30, \"four\"], [12, 28]]")]
    public void AWrongOutlineIsToldAndSavedAsItWasWritten(string outline)
    {
        _builder.Files.Add("Scenes/Wood.slscene", "{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Wood\", \"transform\": {}, \"foliageScatter\": { \"shape\": \"outline\", \"outline\": " + outline + ", \"plants\": [ { \"plant\": \"Foliage/Oak.slfoliage\" } ] } } ] }");
        _builder.Build();

        _builder.Game.Scenes.Load("Scenes/Wood.slscene");
        _builder.Game.Scenes.Save(_builder.Game.Scenes.Main!, "Scenes/Written.slscene");

        _builder.CountWarnings("foliageScatter").Should().Be(1);
        using Stream file = _builder.Files.OpenRead("Scenes/Written.slscene");
        using JsonDocument written = JsonDocument.Parse(file);
        JsonElement kept = written.RootElement.GetProperty("entities")[0].GetProperty("foliageScatter").GetProperty("outline");
        JsonSerializer.Serialize(kept).Should().Be(outline.Replace(" ", ""));
    }

    [Fact]
    public void MoreDensityAddsPlantsAndMovesNone()
    {
        FoliageTable table = _builder.Build();
        Entity scatter = _builder.AddScatter(30, Rule(Grass, 1, 0.3f));
        _builder.Run(1);
        Dictionary<PlantId, Vector3> few = _builder.Find(16);
        _builder.Game.Entities.Destroy(scatter);
        _builder.AddScatter(30, Rule(Grass, 1, 0.6f));
        _builder.Run(2);

        Dictionary<PlantId, Vector3> more = _builder.Find(16);

        few.Count.Should().BeInRange(220, 320);
        more.Count.Should().BeInRange(480, 600);
        table.Count.Should().Be(more.Count);
        foreach (KeyValuePair<PlantId, Vector3> plant in few)
        {
            more[plant.Key].Should().Be(plant.Value);
        }
    }

    [Fact]
    public void ATreeKeepsWhatIsPlacedAfterItAwayAcrossACellsBorder()
    {
        FoliageTable table = _builder.Build();
        PlantRule trees = Rule(Oak, 8, 1);
        trees.KeepsClear = 2;
        _builder.AddScatter(60, trees, Rule(Grass, 1, 1));
        _builder.Run(1);
        PlantHit[] found = new PlantHit[64];
        int oaks = 0;
        for (int row = -4; row < 4; row++)
        {
            for (int column = -4; column < 4; column++)
            {
                LatticePlace place = ScatterLattice.At(column, row, 8, ScatterLattice.SaltOf(Oak, 0));
                if (MathF.Abs(place.X) > 30 || MathF.Abs(place.Z) > 30)
                {
                    continue;
                }

                oaks++;
                table.FindNear(new Vector3(place.X, 0, place.Z), 1.95f, found).Should().Be(1);
            }
        }

        oaks.Should().BeGreaterThan(40);
    }

    [Fact]
    public void AsManyPlantsAreFoundAsThereIsRoomForTheNearestFirst()
    {
        FoliageTable table = _builder.Build();
        _builder.AddScatter(60, Rule(Grass, 1, 1));
        _builder.Run(1);
        PlantHit[] all = new PlantHit[1000];
        PlantHit[] some = new PlantHit[100];

        int count = table.FindNear(Vector3.Zero, 10, all);
        int room = table.FindNear(Vector3.Zero, 10, some);

        count.Should().BeGreaterThan(200);
        room.Should().Be(100);
        for (int i = 1; i < count; i++)
        {
            all[i].Position.LengthSquared().Should().BeGreaterThanOrEqualTo(all[i - 1].Position.LengthSquared());
        }

        some.Should().Equal(all[..100]);
    }

    [Fact]
    public void NothingGrowsUnderARoofNorWithoutGround()
    {
        FoliageTable table = _builder.Build();
        Entity roof = _builder.AddEntity(new Vector3(0, 3, 0));
        PhysicsManager physics = _builder.Game.Physics;
        physics.AddBody(roof, Straylight.Framework.Physics.Bodies.BodyDescription.Of(Straylight.Framework.Physics.Bodies.BodyKindType.Static, physics.Shapes.AddBox(new Vector3(4, 0.2f, 4))));
        _builder.AddScatter(300, Rule(Grass, 2, 1));

        _builder.Run(2);

        PlantHit[] found = new PlantHit[8];
        table.FindNear(Vector3.Zero, 3.9f, found).Should().Be(0);
        table.FindNear(new Vector3(8, 0, 0), 3, found).Should().BePositive();
        // The ground ends 128 metres from the middle.
        table.FindNear(new Vector3(140, 0, 0), 8, found).Should().Be(0);
    }

    [Fact]
    public void PlantsFollowTheGroundAndKeepTheirPlaces()
    {
        FoliageTable table = _builder.Build();
        _builder.AddScatter(20, Rule(Bush, 3, 1));
        _builder.Run(1);
        Dictionary<PlantId, Vector3> before = _builder.Find(12);
        _builder.Terrain.BaseHeights.Fill(1.5f);
        _builder.Terrain.MarkChanged(0, 0, _builder.Terrain.SamplesX - 1, _builder.Terrain.SamplesZ - 1, Straylight.Extensions.Terrain.Ground.TerrainDataType.Heights);

        _builder.Run(4);

        PlantHit[] found = new PlantHit[1];
        foreach (KeyValuePair<PlantId, Vector3> plant in before)
        {
            PlantHit hit;
            table.TryGet(plant.Key, out hit).Should().BeTrue();
            hit.Position.Y.Should().BeApproximately(1.5f, 0.01f);
        }
    }

    [Fact]
    public void ALayerTheGroundLacksIsToldAndCarriesNothing()
    {
        FoliageTable table = _builder.Build();
        PlantRule onSand = Rule(Grass, 1, 1);
        onSand.Layer = "Sand";
        PlantRule onGrass = Rule(Bush, 2, 1);
        onGrass.Layer = "Grass";
        _builder.AddScatter(10, onSand, onGrass);

        _builder.Run(2);

        _builder.CountWarnings("Sand").Should().Be(1);
        table.Count.Should().BeInRange(15, 35);
    }

    [Fact]
    public void ATrunkStopsWhoWalksIntoItUntilItIsFelledAndThenItFalls()
    {
        FoliageTable table = _builder.Build();
        _builder.AddPlant(Oak, new Vector3(3, 0, 4));
        _builder.Run(2);
        PlantId oak = PlantId.At(3, 4);
        Blocks(1.5f).Should().BeTrue();

        table.Fell(oak, Vector3.UnitX).Should().BeTrue();
        table.Fell(oak, Vector3.UnitX).Should().BeFalse();

        ReadOnlySpan<FoliageEvent> events = _builder.Extension.Events.AsSpan();
        events.Length.Should().Be(1);
        events[0].Type.Should().Be(FoliageEventType.Felled);
        Entity trunk = events[0].Other;
        _builder.Game.Entities.IsAlive(trunk).Should().BeTrue();
        table.IsFelled(oak).Should().BeTrue();
        _builder.Run(300);

        // The stump is left; the trunk lies toward where it was pushed.
        Blocks(0.3f).Should().BeTrue();
        Vector3 top = Vector3.Transform(new Vector3(0, 4, 0), _builder.Game.Transforms.GetWorld(trunk));
        top.Y.Should().BeLessThan(1.5f);
        top.X.Should().BeGreaterThan(5);
        PlantHit hit;
        table.TryGetNearest(new Vector3(3, 0, 4), 1, Tag.None, false, out hit).Should().BeFalse();

        table.Regrow(new Vector3(3, 0, 4), 1).Should().Be(1);
        _builder.Run(2);
        Blocks(1.5f).Should().BeTrue();
        _builder.Game.Entities.IsAlive(trunk).Should().BeFalse();
    }

    [Fact]
    public void ClearingMowsWhatHasNoTrunkAndItRegrows()
    {
        FoliageTable table = _builder.Build();
        _builder.AddPlant(Oak, Vector3.Zero);
        _builder.AddScatter(10, Rule(Grass, 1, 1));
        _builder.Run(1);
        int before = _builder.Find(8).Count;

        int cleared = table.Clear(Vector3.Zero, 3, Tag.None);
        _builder.Run(1);

        cleared.Should().BeInRange(20, 36);
        _builder.Find(8).Count.Should().Be(before - cleared);
        PlantHit hit;
        table.TryGetNearest(Vector3.Zero, 1, Tag.None, false, out hit).Should().BeTrue();
        table.Regrow(Vector3.Zero, 3).Should().Be(cleared);
        _builder.Find(8).Count.Should().Be(before);
    }

    [Fact]
    public void ASaveKeepsWhatWasFelledAndWhereItLies()
    {
        FoliageTable table = _builder.Build();
        _builder.AddPlant(Oak, new Vector3(3, 0, 4));
        _builder.AddPlant(Bush, new Vector3(-3, 0, 4));
        _builder.Run(2);
        PlantId oak = PlantId.At(3, 4);
        table.Fell(oak, Vector3.UnitZ);
        table.Clear(new Vector3(-3, 0, 4), 1, Tag.None);
        _builder.Run(200);
        Entity trunk;
        table.TryGetTrunk(oak.Value, out trunk).Should().BeTrue();
        Vector3 lay = _builder.Game.Transforms.GetWorldPosition(trunk);
        Straylight.Framework.Saves.SaveWriter writer = new Straylight.Framework.Saves.SaveWriter(_builder.Game.Tags);
        FoliageSection section = new FoliageSection(_builder.Game, table);
        section.Write(writer);

        section.Reset();
        _builder.Run(1);
        table.IsFelled(oak).Should().BeFalse();
        _builder.Game.Entities.IsAlive(trunk).Should().BeFalse();
        Straylight.Framework.Saves.SaveReader reader = new Straylight.Framework.Saves.SaveReader(writer.Written, _builder.Game.Tags);
        section.Read(ref reader, 1);
        _builder.Run(1);

        table.IsFelled(oak).Should().BeTrue();
        table.TryGetTrunk(oak.Value, out trunk).Should().BeTrue();
        Vector3.Distance(_builder.Game.Transforms.GetWorldPosition(trunk), lay).Should().BeLessThan(0.05f);
        PlantHit hit;
        table.TryGetNearest(new Vector3(-3, 0, 4), 1, Tag.None, false, out hit).Should().BeFalse();
    }

    [Fact]
    public void AFrameInWhichNothingChangedAllocatesNothing()
    {
        FoliageTable table = _builder.Build();
        _builder.AddScatter(30, Rule(Grass, 1, 1));
        _builder.Run(3);
        table.Update(false);
        long before = GC.GetAllocatedBytesForCurrentThread();

        table.Update(false);

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
        table.Changes.Length.Should().Be(0);
    }

    [Fact]
    public void TallPlantsAreABatchACellAndLowOnesOneASquareInTheirOrderOfThinning()
    {
        _builder.Drawing().Build();
        _builder.AddPlant(Oak, new Vector3(3, 0, 4));
        _builder.AddPlant(Oak, new Vector3(40, 0, 50));
        _builder.AddScatter(20, Rule(Grass, 1, 1));

        _builder.Run(2);

        InstanceBatches rows = _builder.Game.Graphics!.GetScene(RenderLayers.World).InstanceBatches;
        int oaks = 0;
        int grasses = 0;
        for (int row = 0; row < rows.Count; row++)
        {
            if (rows.CastsShadows[row])
            {
                oaks++;
                rows.CopyCount[row].Should().Be(2);
                rows.ShadowMesh[row].IsNone.Should().BeFalse();
                rows.Thins[row].Should().BeFalse();
                continue;
            }

            grasses++;
            rows.Thins[row].Should().BeTrue();
            rows.Sway[row].Touch.Should().Be(1);
        }

        oaks.Should().Be(1);
        grasses.Should().Be(4);
        _builder.Table.Fell(PlantId.At(3, 4), Vector3.UnitX);
        _builder.Run(2);
        rows.Count.Should().Be(6);
    }

    [Fact]
    public void AShadowThinsWithTheLeavesAndANeedleTreeKeepsIts()
    {
        const string Spruce = "Foliage/Spruce.slfoliage";
        _builder.Files.Add(Spruce, "{ \"habit\": \"Conifer\", \"variants\": 1 }");
        _builder.Files.Add("Bare.slmood", "{ \"leafFall\": 1 }");
        FoliageTable table = _builder.Drawing().Build();
        _builder.AddPlant(Oak, new Vector3(3, 0, 4));
        _builder.AddPlant(Spruce, new Vector3(20, 0, 20));
        _builder.Run(2);
        InstanceBatches rows = _builder.Game.Graphics!.GetScene(RenderLayers.World).InstanceBatches;
        Plant oak = _builder.Extension.Library.Find(Oak);
        Plant spruce = _builder.Extension.Library.Find(Spruce);
        rows.ShadowMesh[0].Should().Be(oak.GetShadow(0, 0)!.Handle);
        rows.ShadowMesh[1].Should().Be(spruce.GetShadow(0, 0)!.Handle);
        uint version = rows.Version[0];

        _builder.Game.Direction!.TopMood = "Bare.slmood";
        _builder.Run(3);

        oak.GetShadow(0, 1)!.PartCount.Should().Be(1, "no leaves are left to throw any");
        rows.ShadowMesh[0].Should().Be(oak.GetShadow(0, 1)!.Handle);
        rows.ShadowMesh[1].Should().Be(spruce.GetShadow(0, 0)!.Handle);
        rows.Version[0].Should().Be(version, "no copy is sent again");
        table.Changes.Length.Should().Be(0);
    }

    [Fact]
    public void ACrownThinsOutBeforeWhatThePictureIsAboutAndNowhereElse()
    {
        _builder.WithoutGround().Drawing().Build();
        _builder.AddPlant(Oak, Vector3.Zero);
        RenderView view = _builder.Game.Graphics!.MainView;
        view.Camera = CameraSetup.FromPose(CameraProjection.Orthographic(16, 0.1f, 60), new Vector3(0, 7, 30), Quaternion.Identity);
        view.Renderer.RayTracing = false;
        Entity lamp = _builder.AddEntity(new Vector3(0, 7, 20));
        PointLight light = PointLight.Default();
        light.Range = 60;
        light.Intensity = 20000;
        _builder.Game.Graphics.Lights.AddPoint(lamp, in light);
        _builder.Run(2);
        uint[] whole = _builder.ReadPicture();

        _builder.Game.Player = _builder.AddEntity(new Vector3(0, 6, -8));
        _builder.Run(1);
        uint[] behind = _builder.ReadPicture();
        _builder.Game.Transforms.SetWorld(_builder.Game.Player, new Vector3(0, 6, 8), Quaternion.Identity);
        _builder.Run(1);
        uint[] before = _builder.ReadPicture();

        // The wind moves a few pixels from one picture to the next.
        CountOther(whole, behind, 0, 1).Should().BeGreaterThan(0.6f, "it is seen through the crown");
        CountOther(whole, behind, 2.7f, 16).Should().BeLessThan(0.06f);
        CountOther(whole, before, 0, 16).Should().BeLessThan(0.06f, "nothing is before it");
    }

    // The share of the pixels between two distances from the picture's middle, in metres, that are another colour.
    private static float CountOther(uint[] first, uint[] second, float from, float to)
    {
        int all = 0;
        int other = 0;
        for (int i = 0; i < first.Length; i++)
        {
            float distance = Vector2.Distance(new Vector2(i % 64, i / 64), new Vector2(31.5f)) * 16 / 64;
            if (distance >= from && distance < to)
            {
                all++;
                other += first[i] != second[i] ? 1 : 0;
            }
        }

        return other / (float)all;
    }

    // Whether a ray at a height from the south meets the plant at (3, 4).
    private bool Blocks(float height)
    {
        Ray ray = new Ray(new Vector3(3, height, 8), -Vector3.UnitZ);
        RayHit hit;
        return _builder.Game.Physics.Raycast(in ray, 6, LayerMask.Of(PhysicsLayerType.Static), out hit);
    }

    [Fact]
    public void APlantWhoseMaterialIsGoneStandsWithTheExtensionsOwn()
    {
        _builder.Drawing().Build();
        _builder.Files.Add("Foliage/Lost.slfoliage", "{ \"habit\": \"Round\", \"materials\": { \"leaf\": \"Materials/Gone.slmat\" } }");

        Plant lost = _builder.Extension.Library.Find("Foliage/Lost.slfoliage");
        Plant oak = _builder.Extension.Library.Find(Oak);

        lost.Materials[0].Should().Equal(oak.Materials[0]);
    }
}
