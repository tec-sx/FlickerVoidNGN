using System.Numerics;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using static Straylight.Extensions.Foliage.Tests.Placing.FoliageTableTestsBuilder;

namespace Straylight.Extensions.Foliage.Tests.Placing;

public sealed class FieldBrushTests : IDisposable
{
    private const string File = "Scenes/Yard.Foliage.slfield";

    private readonly FoliageTableTestsBuilder _builder = new FoliageTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void HoldingTheBrushAddsNothingAndMoreStrengthAddsThePlantsBetween()
    {
        FoliageTable table = _builder.Build();
        PlantRule grass = Rule(Grass, 0.5f, 1);
        FoliageField field = _builder.AddField(File, grass);
        FieldBrush brush = _builder.Extension.Brush;

        int half = brush.Paint(field, in grass, 0, new Vector3(60, 0, 3), 6, 0.5f, 0, true);
        FieldCopy[] before = field.Get(0, 0).ToArray();
        int again = brush.Paint(field, in grass, 0, new Vector3(60, 0, 3), 6, 0.5f, 0, true);
        int rest = brush.Paint(field, in grass, 0, new Vector3(60, 0, 3), 6, 1, 0, true);
        _builder.Run(2);

        // A disc of 6 metres has 452 squares of half a metre.
        half.Should().BeInRange(200, 250);
        again.Should().Be(0);
        (half + rest).Should().BeInRange(430, 475);
        field.Get(1, 0).Length.Should().BeGreaterThan(0, "the disc lies over a cell's border");
        table.Count.Should().Be(field.Count);
        field.Get(0, 0).ToArray().Should().Contain(before);
        table.FindNear(new Vector3(60, 0, 3), 1, new PlantHit[4]).Should().Be(4);
    }

    [Fact]
    public void ThinningLeavesAnEvenShareAndErasingNothing()
    {
        _builder.Build();
        PlantRule grass = Rule(Grass, 0.5f, 0.8f);
        PlantRule bush = Rule(Bush, 2, 1);
        PlantRule[] palette = new PlantRule[] { grass, bush };
        FoliageField field = _builder.AddField(File, palette);
        FieldBrush brush = _builder.Extension.Brush;
        int blades = brush.Paint(field, in grass, 0, Vector3.Zero, 6, 1, 0, true);
        int bushes = brush.Paint(field, in bush, 1, Vector3.Zero, 6, 1, 0, true);
        brush.Place(field, 0, new Vector3(1.11f, 0, 1.11f), 0, 1, 0, false).Should().BeTrue();
        brush.Place(field, 0, new Vector3(1.11f, 0, 1.11f), 0, 1, 0, false).Should().BeFalse();

        int thinned = brush.Thin(field, palette, 0, Vector3.Zero, 7, 0.5f, 0);
        thinned.Should().BeInRange((int)(blades * 0.4f), (int)(blades * 0.6f));
        brush.Thin(field, palette, 0, Vector3.Zero, 7, 0.5f, 0).Should().Be(0);
        field.Find(1.11f, 1.11f).Should().BeGreaterThanOrEqualTo(0, "it was set by hand");

        brush.Thin(field, palette, 0, Vector3.Zero, 7, 1, 0);
        field.Count.Should().Be(bushes);
        brush.Thin(field, palette, -1, Vector3.Zero, 7, 1, 0);
        field.Count.Should().Be(0);
    }

    [Fact]
    public void PaintedPlantsFollowTheGroundAndARockCarriesItsOwn()
    {
        FoliageTable table = _builder.Build();
        PlantRule bush = Rule(Bush, 2, 1);
        FoliageField field = _builder.AddField(File, bush);
        FieldBrush brush = _builder.Extension.Brush;
        brush.Place(field, 0, new Vector3(3, 0, 4), 0, 1, 0, false);
        brush.Place(field, 0, new Vector3(8, 2.5f, 4), 0, 1, 0, true);
        _builder.Run(2);

        Span<float> heights = _builder.Terrain.BaseHeights;
        heights.Fill(1.5f);
        _builder.Terrain.MarkChanged(0, 0, _builder.Terrain.SamplesX - 1, _builder.Terrain.SamplesZ - 1, Straylight.Extensions.Terrain.Ground.TerrainDataType.Heights);
        _builder.Run(6);

        PlantHit hit;
        table.TryGetNearest(new Vector3(3, 1.5f, 4), 0.2f, Tag.None, false, out hit).Should().BeTrue();
        hit.Position.Y.Should().BeApproximately(1.5f, 1e-3f);
        table.TryGetNearest(new Vector3(8, 2.5f, 4), 0.2f, Tag.None, false, out hit).Should().BeTrue();
        hit.Position.Y.Should().Be(2.5f);
    }

    [Fact]
    public void ATreeSetInPaintedGrassKeepsItAwayAndGivesItBack()
    {
        FoliageTable table = _builder.Build();
        PlantRule oak = Rule(Oak, 8, 1);
        oak.KeepsClear = 2;
        PlantRule grass = Rule(Grass, 0.5f, 1);
        FoliageField field = _builder.AddField(File, oak, grass);
        FieldBrush brush = _builder.Extension.Brush;
        int blades = brush.Paint(field, in grass, 1, new Vector3(10, 0, 10), 5, 1, 0, true);
        brush.Place(field, 0, new Vector3(10, 0, 10), 0, 1, 0, false);
        _builder.Run(2);
        table.Count.Should().BeInRange(blades - 60, blades - 40);

        FieldCopy taken;
        brush.Take(field, 10, 10, out taken).Should().BeTrue();
        _builder.Run(2);

        taken.Entry.Should().Be(0);
        table.Count.Should().Be(blades);
    }

    [Fact]
    public void AFieldIsReadFromItsFileWithItsSceneAndWrittenAsItWas()
    {
        FoliageField painted = new FoliageField();
        painted.Set(0, 0, new FieldCopy[] { FieldCopy.Make(3, 0, 4, 0, 1, 1, 0, false, false), FieldCopy.Make(5, 0, 4, 0, 1, 9, 0, false, false) });
        _builder.Files.Add(File, painted.Write());
        _builder.Files.Add("Scenes/Yard.slscene", "{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Foliage\", \"foliageField\": { \"file\": \"" + File + "\", \"palette\": [ { \"plant\": \"" + Grass + "\" }, { \"plant\": \"" + Oak + "\", \"shore\": [2, 1000] } ] } } ] }");
        FoliageTable table = _builder.Build();

        _builder.Game.Scenes.Load("Scenes/Yard.slscene");
        _builder.Run(4);

        Entity entity;
        FoliageField? field = table.FindField(File, out entity);
        field.Should().NotBeNull();
        field!.Count.Should().Be(2);
        table.Count.Should().Be(1, "the palette has no tenth plant");
        PlantHit hit;
        table.TryGetNearest(new Vector3(3, 0, 4), 1, Tag.None, false, out hit).Should().BeTrue();
        hit.Species.Should().Be(_builder.Game.Tags.Get("Plant.Tree.Oak"));
    }

    [Fact]
    public void ReedsStandInTheShallowsAndGrassStaysDry()
    {
        const string Reed = "Foliage/Reed.slfoliage";
        _builder.Files.Add(Reed, "{ \"habit\": \"Reed\", \"variants\": 1, \"species\": \"Plant.Reed\" }");
        _builder.Files.Add("Scenes/Lake.slscene", "{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Lake\", \"transform\": { \"position\": [0, 0, 0] }, \"water\": { \"shape\": \"lake\", \"outline\": [[-14, -14], [14, -14], [14, 14], [-14, 14]], \"depth\": 2, \"carve\": true, \"bank\": 3 } } ] }");
        FoliageTable table = _builder.Build();
        _builder.Game.Scenes.Load("Scenes/Lake.slscene");
        _builder.Run(4);
        PlantRule reed = Rule(Reed, 1, 1);
        reed.Depth = new Vector2(0, 0.5f);
        reed.Shore = new Vector2(0, 1.5f);
        reed.Slope = new Vector2(0, 90);
        PlantRule grass = Rule(Grass, 1, 1);
        grass.Shore = new Vector2(1, PlantRule.MostShore);
        _builder.AddScatter(50, reed, grass);

        _builder.Run(4);

        int reeds = 0;
        int blades = 0;
        foreach (KeyValuePair<PlantId, Vector3> plant in _builder.Find(26))
        {
            PlantHit hit;
            table.TryGet(plant.Key, out hit);
            float level;
            float depth;
            _builder.Water.Waters.TryGetLevel(hit.Position.X, hit.Position.Z, out level, out depth);
            float shore;
            _builder.Water.Waters.TryGetShoreDistance(hit.Position.X, hit.Position.Z, 100, out shore);
            if (hit.Species == _builder.Game.Tags.Get("Plant.Reed"))
            {
                reeds++;
                depth.Should().BeLessThan(0.65f);
                shore.Should().BeLessThan(2);
            }
            else
            {
                blades++;
                depth.Should().BeLessThan(0.15f);
                shore.Should().BeGreaterThan(0.4f);
            }
        }

        reeds.Should().BeGreaterThan(40);
        blades.Should().BeGreaterThan(800);
    }
}
