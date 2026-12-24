using System.Diagnostics;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Water.Tests;

public sealed class WaterTableTests : IDisposable
{
    private readonly WaterTableTestsBuilder _builder = new WaterTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ALakeStandsInTheHollowOfTheGroundAndEndsAtItsBank()
    {
        WaterTable waters = _builder.WithGround(Bowl).Build();
        Entity lake = _builder.AddLake(Vector3.Zero, 16);
        _builder.Run(2);

        bool inIt = waters.TrySample(Vector3.Zero, out WaterSample middle);
        bool ashore = waters.TrySample(new Vector3(14, 1, 0), out _);

        inIt.Should().BeTrue();
        middle.Body.Should().Be(lake);
        middle.Height.Should().BeApproximately(0, 0.3f);
        (middle.Height - middle.Depth).Should().BeApproximately(-2, 0.1f, "the bed is the Terrain's");
        ashore.Should().BeFalse("the bowl's side comes out of the water at 10 m");
    }

    [Fact]
    public void ALakeWithoutATerrainLiesOverWhatStillBodiesAreThere()
    {
        WaterTable waters = _builder.Build();
        _builder.AddFloor(new Vector3(0, -1.5f, 0), new Vector3(20, 0.5f, 20));
        _builder.AddLake(Vector3.Zero, 8);
        _builder.Run(2);

        waters.TryGetLevel(0, 0, out float level, out float depth).Should().BeTrue();

        level.Should().Be(0);
        depth.Should().BeApproximately(1.5f, 0.02f);
    }

    [Fact]
    public void ARiverGivenAnotherShapeIsTheWaterItWasUntilTheNewOneIsBaked()
    {
        WaterTable waters = _builder.WithGround(Flat).Build();
        Entity river = _builder.AddRiver(true, WaterTableTestsBuilder.Point(0, 0, 10), WaterTableTestsBuilder.Point(0, 0, -10));
        _builder.Run(2);
        WaterShape bent = new WaterShape();
        bent.Points = new RiverPoint[] { WaterTableTestsBuilder.Point(0, 0, 10), WaterTableTestsBuilder.Point(12, 0, 0, 6), WaterTableTestsBuilder.Point(0, 0, -10) };

        waters.Add(river, bent).Should().BeTrue();
        int count = waters.Count;
        bool still = waters.TryGetLevel(0, 0, out _, out _);
        _builder.Run(40);

        count.Should().Be(1);
        still.Should().BeTrue();
        waters.TryGetLevel(0, 0, out _, out _).Should().BeFalse("it runs round by x = 12 now");
        _builder.Terrain.Table.TryGetHeight(0, 0, out float ground).Should().BeTrue();
        ground.Should().BeApproximately(0, 0.001f, "it cuts no bed any more, so the ground is as it was");
    }

    [Fact]
    public void AMovedStillBodyIsInTheBedOnceItWasQuietForAQuarterOfASecond()
    {
        WaterTable waters = _builder.Build();
        _builder.AddFloor(new Vector3(0, -2, 0), new Vector3(20, 0.5f, 20));
        _builder.AddLake(Vector3.Zero, 8);
        _builder.Run(2);

        _builder.AddFloor(new Vector3(0, -0.5f, 0), new Vector3(2, 0.25f, 2));
        _builder.Run(40);

        waters.TryGetLevel(0, 0, out _, out float depth).Should().BeTrue();
        depth.Should().BeApproximately(0.5f, 0.02f);
    }

    [Fact]
    public void ARiverRunsDownhillBetweenItsBanksAndFasterInItsMiddle()
    {
        WaterTable waters = _builder.Build();
        _builder.AddRiver(WaterTableTestsBuilder.Point(0, 3, -20), WaterTableTestsBuilder.Point(0, 2.5f, 0), WaterTableTestsBuilder.Point(0, 2, 20));
        _builder.Run(2);

        waters.TrySample(new Vector3(0, 2, -10), out WaterSample above).Should().BeTrue();
        waters.TrySample(new Vector3(0, 2, 10), out WaterSample below).Should().BeTrue();
        waters.TrySample(new Vector3(1.6f, 2, 10), out WaterSample beside).Should().BeTrue();
        bool ashore = waters.TrySample(new Vector3(4, 2, 0), out _);

        above.Height.Should().BeGreaterThan(below.Height + 0.3f);
        below.Velocity.Z.Should().BeGreaterThan(0.8f, "it runs to where its points go");
        beside.Velocity.Length().Should().BeLessThan(below.Velocity.Length() * 0.9f, "it drags at its bank");
        ashore.Should().BeFalse();
    }

    [Fact]
    public void ARiverParesRoundARockThatStandsInIt()
    {
        WaterTable waters = _builder.Build();
        _builder.AddFloor(new Vector3(0, 0.5f, 0), new Vector3(0.6f, 1.2f, 0.6f));
        _builder.AddRiver(WaterTableTestsBuilder.Point(0, 0, -12, 5), WaterTableTestsBuilder.Point(0, 0, 0, 5), WaterTableTestsBuilder.Point(0, 0, 12, 5));
        _builder.Run(2);

        waters.TrySample(new Vector3(-1.4f, -0.2f, -1), out WaterSample left).Should().BeTrue();
        waters.TrySample(new Vector3(1.4f, -0.2f, -1), out WaterSample right).Should().BeTrue();
        waters.TrySample(new Vector3(1.4f, -0.2f, -9), out WaterSample far).Should().BeTrue();

        left.Velocity.X.Should().BeLessThan(-0.05f, "before the rock it turns to the left of it");
        right.Velocity.X.Should().BeGreaterThan(0.05f, "and to the right of it");
        right.Velocity.Length().Should().BeGreaterThan(far.Velocity.Length(), "less room is left there");
    }

    [Fact]
    public void ARiverThatCarvesCutsItsBedIntoTheTerrain()
    {
        WaterTable waters = _builder.WithGround(Flat).Build();
        _builder.AddRiver(true, WaterTableTestsBuilder.Point(0, -0.4f, -20), WaterTableTestsBuilder.Point(0, -0.6f, 20));
        _builder.Run(3);

        _builder.Terrain.Table.TryGetHeight(0, 0, out float bed).Should().BeTrue();
        _builder.Terrain.Table.TryGetHeight(12, 0, out float beside).Should().BeTrue();
        waters.TrySample(new Vector3(0, -0.6f, 0), out WaterSample sample).Should().BeTrue();

        bed.Should().BeApproximately(-1.5f, 0.1f, "its surface there is at -0.5 and its points say 1 m deep");
        beside.Should().Be(0);
        sample.Depth.Should().BeApproximately(1, 0.15f);
    }

    [Fact]
    public void ALakeTakesInTheCurrentOfTheRiverThatRunsIntoIt()
    {
        WaterTable waters = _builder.WithGround(Bowl).Build();
        _builder.AddLake(Vector3.Zero, 16);
        _builder.AddRiver(true, WaterTableTestsBuilder.Point(0, 1, -25, 4, 0.8f, 1.5f), WaterTableTestsBuilder.Point(0, 0, -7, 4, 0.8f, 1.5f));
        _builder.Run(40);

        waters.TrySample(new Vector3(0, -0.5f, -4), out WaterSample before).Should().BeTrue();
        waters.TrySample(new Vector3(6, -0.5f, 0), out WaterSample aside).Should().BeTrue();

        before.Velocity.Z.Should().BeGreaterThan(0.4f);
        aside.Velocity.Length().Should().BeLessThan(0.1f);
    }

    [Fact]
    public void ALakeLosesTheCurrentOfARiverThatIsTakenAway()
    {
        WaterTable waters = _builder.WithGround(Bowl).Build();
        _builder.AddLake(Vector3.Zero, 16);
        Entity river = _builder.AddRiver(WaterTableTestsBuilder.Point(0, 1, -25, 4, 0.8f, 1.5f), WaterTableTestsBuilder.Point(0, 0, -7, 4, 0.8f, 1.5f));
        _builder.Run(40);
        waters.TrySample(new Vector3(0, -0.5f, -4), out WaterSample before).Should().BeTrue();

        _builder.Game.Entities.SetActive(river, false);
        _builder.Run(40);

        waters.TrySample(new Vector3(0, -0.5f, -4), out WaterSample after).Should().BeTrue();
        before.Velocity.Z.Should().BeGreaterThan(0.4f);
        after.Velocity.Length().Should().BeLessThan(0.01f);
    }

    [Fact]
    public void ALakeUnderItsBedIsNotDrawnAndComesBackWithItsLevel()
    {
        WaterTable waters = _builder.WithGround(Bowl).Drawing().Build();
        Entity lake = _builder.AddLake(Vector3.Zero, 16);
        _builder.Run(3);
        WaterSurfaces surfaces = _builder.Game.Graphics!.GetScene(RenderLayers.World).Waters;
        int full = surfaces.Count;

        _builder.Lift(lake, -10);
        _builder.Run(40);
        int empty = surfaces.Count;
        _builder.Lift(lake, 0);
        _builder.Run(40);

        full.Should().Be(1);
        empty.Should().Be(0, "no hollow is so deep");
        surfaces.Count.Should().Be(1);
        waters.TryGetLevel(0, 0, out _, out _).Should().BeTrue();
    }

    [Fact]
    public void ASeaIsDrawnWithCellsFitForTheWavesOfTheLookItGets()
    {
        WaterTable waters = _builder.WithScene("{ \"id\": \"0000000000000001\", \"name\": \"Sea\", \"transform\": {}, \"water\": { \"shape\": \"sea\", \"look\": \"Extensions/Water/Looks/GreySea.slwater\" } }").Drawing().Build();
        _builder.Run(3);
        float swell = waters.Bodies[0].MeshCell;
        WaterShape calm = new WaterShape();
        calm.Type = WaterShapeType.Sea;
        calm.Look = "Extensions/Water/Looks/CalmLake.slwater";

        waters.Add(waters.Bodies[0].Entity, calm);
        _builder.Run(40);

        swell.Should().Be(2, "its waves are 28 metres long");
        waters.Bodies[0].MeshCell.Should().Be(0.625f, "an eighth of its waves' length");
    }

    [Fact]
    public void ALevelThatIsMovedMovesTheWaterlineAndIsTold()
    {
        WaterTable waters = _builder.WithGround(Bowl).Build();
        Entity lake = _builder.AddLake(Vector3.Zero, 20);
        _builder.Run(2);

        _builder.Lift(lake, 0.5f);
        _builder.Run(1);
        bool told = waters.Changes.Length > 0;
        for (int i = 0; i < 30; i++)
        {
            _builder.Run(1);
            told = told || waters.Changes.Length > 0;
        }

        told.Should().BeTrue();
        waters.TryGetLevel(0, 0, out float level, out float depth).Should().BeTrue();
        level.Should().Be(0.5f);
        depth.Should().BeApproximately(2.5f, 0.1f);
        waters.TryGetLevel(11.5f, 0, out _, out _).Should().BeTrue("the bank there was dry before");
    }

    [Fact]
    public void AStoneTakenOutAndPutBackLeavesTheWaterAloneAndAnotherDoesNot()
    {
        WaterTable waters = _builder.WithGround(Bowl).Build();
        _builder.AddLake(Vector3.Zero, 20);
        Vector3 half = new Vector3(1, 0.5f, 1);
        Entity stone = _builder.AddFloor(new Vector3(3, -1, 0), half);
        _builder.Run(60);

        _builder.Game.Entities.Destroy(stone);
        _builder.AddFloor(new Vector3(3, -1, 0), half);
        int same = CountChanges(waters, 60);
        _builder.AddFloor(new Vector3(-3, -1, 0), half);
        int another = CountChanges(waters, 60);

        same.Should().Be(0);
        another.Should().Be(1);
        waters.TryGetLevel(-3, 0, out _, out float depth).Should().BeTrue();
        depth.Should().BeApproximately(1, 0.05f);
    }

    private int CountChanges(WaterTable waters, int frames)
    {
        int count = 0;
        for (int i = 0; i < frames; i++)
        {
            _builder.Run(1);
            count += waters.Changes.Length;
        }

        return count;
    }

    [Fact]
    public void TheShoreIsAsFarAsTheBankIs()
    {
        WaterTable waters = _builder.WithGround(Bowl).Build();
        _builder.AddLake(Vector3.Zero, 16);
        _builder.Run(2);

        waters.TryGetShoreDistance(6, 0, 100, out float inIt).Should().BeTrue();
        waters.TryGetShoreDistance(12, 0, 100, out float ashore).Should().BeTrue();
        bool near = waters.TryGetShoreDistance(0, 0, 3, out _);

        inIt.Should().BeApproximately(-4, 0.6f);
        ashore.Should().BeApproximately(2, 0.6f);
        near.Should().BeFalse("the waterline is 10 m off");
    }

    [Fact]
    public void TheGroundUnderWaterIsShallowAndThenDeepForThePaths()
    {
        _builder.WithGround(Bowl).Build();
        _builder.AddLake(Vector3.Zero, 16);
        _builder.Run(2);

        NavigationAreas areas = _builder.Game.Navigation.Areas;
        areas.TryFind(_builder.Game.Tags.Get("Water.Shallow"), out byte shallow).Should().BeTrue();
        areas.TryFind(_builder.Game.Tags.Get("Water.Deep"), out byte deep).Should().BeTrue();
        areas.GetCost(deep).Should().BeGreaterThan(areas.GetCost(shallow));
        areas.Count.Should().BePositive("the lake covers the ground it stands over");
    }

    [Fact]
    public void ASeaComesAgainWithItsSceneLoadedAnewInTheSameFrame()
    {
        WaterTable waters = _builder.WithScene("{ \"id\": \"0000000000000001\", \"name\": \"Sea\", \"transform\": {}, \"water\": { \"shape\": \"sea\" } }").Build();
        SceneManager scenes = _builder.Game.Scenes;
        Scene first = scenes.Loaded[0];

        scenes.Unload(first);
        scenes.Load(first.Path);
        _builder.Run(2);

        waters.Count.Should().Be(1);
        _builder.Game.Entities.IsAlive(waters.GetEntity(0)).Should().BeTrue();
        waters.TryGetLevel(3, 4, out _, out _).Should().BeTrue();
        _builder.Warnings().Should().BeEmpty();
    }

    [Fact]
    public void TheSeaGoesOnPastWhatIsKnownOfItsBed()
    {
        WaterTable waters = _builder.WithScene("{ \"id\": \"0000000000000001\", \"name\": \"Sea\", \"transform\": { \"position\": [0, 1, 0] }, \"water\": { \"shape\": \"sea\", \"look\": \"Extensions/Water/Looks/GreySea.slwater\", \"heading\": 250 } }").Build();
        _builder.Run(1);

        waters.TrySample(new Vector3(9000, 0, -20000), out WaterSample sample).Should().BeTrue();

        sample.Height.Should().BeApproximately(1, 4);
        sample.Depth.Should().BeGreaterThan(30);
    }

    [Fact]
    public void ABodyGoesWithItsEntityAndLeavesNoWater()
    {
        WaterTable waters = _builder.WithGround(Bowl).Build();
        Entity lake = _builder.AddLake(Vector3.Zero, 16);
        _builder.Run(2);

        _builder.Game.Entities.Destroy(lake);
        _builder.Run(2);

        waters.Count.Should().Be(0);
        waters.TrySample(Vector3.Zero, out _).Should().BeFalse();
        _builder.Game.Navigation.Areas.Count.Should().Be(0);
    }

    [Fact]
    public void ARiverOfAKilometreIsBakedInOneGo()
    {
        WaterTable waters = _builder.Build();
        RiverPoint[] points = new RiverPoint[64];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = WaterTableTestsBuilder.Point(12 * MathF.Sin(i * 0.7f), 64 - i, i * 16, 8);
        }

        _builder.AddRiver(points);
        long start = Stopwatch.GetTimestamp();
        _builder.Run(1);
        double first = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        for (int i = 0; i < 1000 && !waters.IsBaked(0); i++)
        {
            _builder.Run(1);
        }

        double all = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Console.WriteLine("Total: a kilometre of river costs its first frame " + first.ToString("0.0") + " ms and is baked after " + all.ToString("0.0") + " ms");

        waters.IsBaked(0).Should().BeTrue();
        waters.TrySample(new Vector3(0, 60, 1), out _).Should().BeTrue();
    }

    [Fact]
    public void AskingAllocatesNothing()
    {
        WaterTable waters = _builder.WithGround(Bowl).Build();
        _builder.AddLake(Vector3.Zero, 16);
        _builder.AddRiver(true, WaterTableTestsBuilder.Point(0, 1, -28), WaterTableTestsBuilder.Point(0, 0, -7));
        _builder.Run(30);
        Vector3 point = new Vector3(2, -0.5f, 1);
        waters.TrySample(point, out _);

        const int Times = 20000;
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < Times; i++)
        {
            point.X = i % 7;
            waters.TrySample(point, out _);
        }

        double microseconds = Stopwatch.GetElapsedTime(start).TotalMicroseconds / Times;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine("Total: a sample of the water costs " + microseconds.ToString("0.000") + " microseconds");

        allocated.Should().Be(0);
    }

    // 2 m deep in the middle, at the level 10 m from it.
    private static float Bowl(float x, float z)
    {
        float away = MathF.Sqrt((x * x) + (z * z));
        return MathF.Min((away * 0.2f) - 2, 3);
    }

    private static float Flat(float x, float z)
    {
        return 0;
    }
}
