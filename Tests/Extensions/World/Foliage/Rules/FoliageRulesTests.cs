using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Extensions.Foliage.Tests.Placing;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using static Straylight.Extensions.Foliage.Tests.Placing.FoliageTableTestsBuilder;

namespace Straylight.Extensions.Foliage.Tests.Rules;

public sealed class FoliageRulesTests : IDisposable
{
    private readonly FoliageTableTestsBuilder _builder = new FoliageTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ARuleFindsATreeInTheThickOfTheGrassAndFellsItAwayFromWhoStandsThere()
    {
        _builder.Build();
        _builder.AddPlant(Oak, new Vector3(3, 0, 4));
        _builder.AddScatter(20, Rule(Grass, 0.4f, 1));
        Entity somebody = _builder.AddEntity(new Vector3(0, 0, 4));
        _builder.Run(2);

        Holds(somebody, "\"species\": \"Plant.Tree\", \"radius\": 2").Should().BeFalse();
        Holds(somebody, "\"species\": \"Plant.Tree\", \"radius\": 4").Should().BeTrue();
        Holds(somebody, "\"species\": \"Plant.Tree\", \"radius\": 4, \"felled\": true").Should().BeFalse();
        Apply(somebody, "fellPlant", "\"species\": \"Plant.Tree\", \"radius\": 4");
        ReadOnlySpan<FoliageEvent> events = _builder.Extension.Events.AsSpan();
        events.Length.Should().Be(1);
        events[0].Direction.Should().Be(Vector3.UnitX);

        Holds(somebody, "\"species\": \"Plant.Tree\", \"radius\": 4").Should().BeFalse();
        Holds(somebody, "\"species\": \"Plant.Tree\", \"radius\": 4, \"felled\": true").Should().BeTrue();
        Apply(somebody, "regrowPlants", "\"radius\": 4");
        Holds(somebody, "\"species\": \"Plant.Tree\", \"radius\": 4").Should().BeTrue();
    }

    [Fact]
    public void ARuleClearsTheGrassAndLeavesTheTree()
    {
        _builder.Build();
        _builder.AddPlant(Oak, new Vector3(1, 0, 0));
        _builder.AddScatter(20, Rule(Grass, 0.4f, 1));
        Entity somebody = _builder.AddEntity(Vector3.Zero);
        _builder.Run(2);

        Apply(somebody, "clearPlants", "\"radius\": 3");

        Holds(somebody, "\"species\": \"Plant.Tree\", \"radius\": 2").Should().BeTrue();
        PlantHit[] found = new PlantHit[8];
        _builder.Table.FindNear(Vector3.Zero, 2, found).Should().Be(1);
    }

    private bool Holds(Entity target, string fields)
    {
        RuleContext context = Context(target);
        return _builder.Game.Rules.ReadCondition(Fields("plantNear", fields)).Evaluate(in context);
    }

    private void Apply(Entity target, string type, string fields)
    {
        RuleContext context = Context(target);
        _builder.Game.Rules.ReadEffect(Fields(type, fields)).Apply(in context);
    }

    private static JsonElement Fields(string type, string fields)
    {
        return JsonDocument.Parse("{ \"type\": \"" + type + "\", " + fields + " }").RootElement;
    }

    private RuleContext Context(Entity target)
    {
        return new RuleContext(Entity.None, target, _builder.Game.Facts, _builder.Game.EntityTags, _builder.Game.Entities);
    }
}
