using System.Globalization;
using System.Numerics;
using System.Text;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>A house changed is made again a storey or a roof at a time, and comes out as one made new from the changed plan.</summary>
public sealed class BuildingPiecesTests : IDisposable
{
    private const string Door = "{ \"id\": 40, \"wall\": 5, \"along\": 2, \"width\": 1.2, \"height\": 2.1, \"anchor\": \"bottom\", " +
        "\"door\": { \"leaves\": 1, \"motion\": \"swing\", \"hinge\": \"right\", \"opens\": \"out\", \"angle\": 90 } }";

    private const string Window = "{ \"id\": 41, \"wall\": 25, \"along\": 5, \"width\": 1.2, \"height\": 1.2, \"anchor\": \"free\", \"lift\": 0.9, \"window\": true, \"glass\": true }";

    private const string Stairs = "\"stairs\": [ { \"id\": 30, \"x\": 2, \"z\": 1.2, \"heading\": 90, \"width\": 1.2 } ]";

    private readonly ArchitectExtensionTestsBuilder _builder = new ArchitectExtensionTestsBuilder();
    private readonly List<string> _problems = new List<string>();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AWallMovedInsideOneStoreyMakesThatStoreyAlone()
    {
        BuildingPlan plan = Build();
        plan.Storeys[1].Pillars.Add(new PlanPillar(50, 6, 4));

        Made(plan).Should().Be(1);
        Made(plan).Should().Be(0, "nothing changed");
    }

    [Fact]
    public void AnOutsideWallMovedMakesItsStoreyAndTheCeilingUnderIt()
    {
        BuildingPlan plan = Build();
        plan.Storeys[1].Corners[1].X = 7;
        plan.Storeys[1].Corners[2].X = 7;

        Made(plan).Should().Be(2, "the storey under it has its ceiling cut by what stands on it");
    }

    [Fact]
    public void ARoofChangedLeavesTheStoreysAndAWallOfTheTopStoreyTakesItsRoofAlong()
    {
        BuildingPlan plan = Build();
        plan.Roofs[0].Pitch = 40;
        Made(plan).Should().Be(1);

        plan.Storeys[2].Corners[1].X = 7;
        plan.Storeys[2].Corners[2].X = 7;
        Made(plan).Should().Be(3, "the storey, the ceiling under it and the roof on it");
    }

    [Fact]
    public void AStoreyLeftAsItIsKeepsItsDoorItsWaysForSoundAndWhatWasToldOfIt()
    {
        BuildingPlan plan = Build();
        plan.Storeys[0].Openings.Add(new PlanOpening(42, 7, 0.1f) { Width = 1, Height = 2 });
        Made(plan);
        int ways = _builder.Buildings.Portals.Count;
        List<string> told = new List<string>(_problems);

        plan.Storeys[1].Pillars.Add(new PlanPillar(50, 6, 4));
        Made(plan).Should().Be(1);

        told.Should().NotBeEmpty();
        _problems.Should().Equal(told);
        _builder.Buildings.Portals.Should().HaveCount(ways);
        List<Entity> leaves = new List<Entity>();
        _builder.Buildings.GetLeaves(_builder.Building, 40, leaves).Should().Be(1);
    }

    [Fact]
    public void APartDestroyedByItselfIsMadeAgainWithItsStorey()
    {
        BuildingPlan plan = Build();
        _builder.Game.Entities.Destroy(_builder.FindPart("wall.2.26"));
        _builder.Run();

        Made(plan).Should().Be(1);

        _builder.FindPart("wall.2.26").IsNone.Should().BeFalse();
    }

    [Fact]
    public void AHouseChangedStepByStepIsTheHouseMadeNewFromItsLastPlan()
    {
        BuildingPlan plan = Build();
        Edit(plan, 0);
        Edit(plan, 1);
        Edit(plan, 2);
        Edit(plan, 3);
        Edit(plan, 4);
        Edit(plan, 5);
        Edit(plan, 6);
        Edit(plan, 7);
    }

    private void Edit(BuildingPlan plan, int step)
    {
        switch (step)
        {
            case 0:
                plan.Storeys[0].Corners[2].Z = 7;
                plan.Storeys[0].Corners[3].Z = 7;
                break;
            case 1:
                plan.Storeys[1].Height = 2.6f;
                plan.Stack();
                break;
            case 2:
                plan.Storeys[0].Stairs[0].Width = 1.4f;
                break;
            case 3:
                plan.Wall = 0.4f;
                break;
            case 4:
                plan.Storeys[2].Holes.Add(new PlanHole(60) { Points = new Vector2[] { new Vector2(5, 3), new Vector2(6, 3), new Vector2(6, 4), new Vector2(5, 4) } });
                break;
            case 5:
                plan.Elevators[0].X = 6.4f;
                break;
            case 6:
                plan.TrimMaterial = "Engine/Rendering/Materials/Brass.slmat";
                break;
            default:
                plan.Storeys.RemoveAt(1);
                plan.Stack();
                break;
        }

        Made(plan);
        string row = _builder.Write(_builder.Building, BuildingKind.Key);
        using ArchitectExtensionTestsBuilder other = new ArchitectExtensionTestsBuilder();
        other.WithBuilding(row, string.Empty).Build();
        Describe(_builder).Should().Equal(Describe(other), "step " + step);
    }

    private static List<string> Describe(ArchitectExtensionTestsBuilder builder)
    {
        List<string> parts = new List<string>();
        SolidTable solids = builder.Game.Solids;
        foreach (Entity part in builder.Buildings.GetParts(builder.Building))
        {
            StringBuilder text = new StringBuilder(builder.Game.Names.GetName(part));
            Vector3 place = builder.Game.Transforms.GetLocal(part).Position;
            text.Append(CultureInfo.InvariantCulture, $" at {place}");
            if (solids.Has(part))
            {
                Solid solid = solids.Get(part);
                text.Append(CultureInfo.InvariantCulture, $" of {solids.GetDescription(part).Material}");
                for (int i = 0; i < solid.PointCount; i++)
                {
                    text.Append(CultureInfo.InvariantCulture, $" {solid.GetPoint(i)}");
                }
            }

            parts.Add(text.ToString());
        }

        parts.Add("ways for sound: " + builder.Buildings.Portals.Count);
        parts.Sort(StringComparer.Ordinal);
        return parts;
    }

    private long Made(BuildingPlan plan)
    {
        long before = _builder.Buildings.PiecesMade;
        _problems.Clear();
        _builder.Buildings.Set(_builder.Building, plan, _problems);
        return _builder.Buildings.PiecesMade - before;
    }

    private BuildingPlan Build()
    {
        string storeys = ArchitectExtensionTestsBuilder.Storey(0, "0", "3", 5, "\"openings\": [ " + Door + " ], " + Stairs) + ", " +
            ArchitectExtensionTestsBuilder.Storey(1, "3.2", "2.8", 15, string.Empty) + ", " +
            ArchitectExtensionTestsBuilder.Storey(2, "6.2", "2.8", 25, "\"openings\": [ " + Window + " ]");
        string more = "\"roofs\": [ { \"id\": 1, \"storey\": 2, \"kind\": \"hip\" } ], \"elevators\": [ { \"id\": 1, \"x\": 6.6, \"z\": 1.5, \"from\": 0, \"to\": 2 } ], " +
            "\"trimMaterial\": \"Engine/Rendering/Materials/Wood.slmat\"";
        _builder.WithBuilding(ArchitectExtensionTestsBuilder.House(storeys, more), string.Empty).Build();
        return _builder.Buildings.GetPlan(_builder.Building);
    }
}
