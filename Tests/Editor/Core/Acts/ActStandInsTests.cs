using System.Text.Json.Nodes;
using Straylight.Editor.Core.Acts;

namespace Straylight.Editor.Tests.Core.Acts;

public sealed class ActStandInsTests
{
    [Theory]
    [InlineData("Apple", "Apple")]
    [InlineData("Crate", "Apple Crate")]
    [InlineData("Lantern", "Hand Lantern")]
    [InlineData("Letter", "Box")]
    public void AThingIsTriedWithTheOneItsNameEndsInAPropFirst(string thing, string wanted)
    {
        List<ActStandIn> things = [Make("Crate", "meshLook"), Make("Apple Crate", "prop"), Make("Apple", "meshLook"), Make("Hand Lantern", "prop"), Make("Box", "solid")];

        List<ActStandIn> sorted = ActStandIns.SortThings(things, thing);

        sorted[0].Name.Should().Be(wanted);
        sorted.Should().BeEquivalentTo(things);
    }

    [Fact]
    public void WhoeverStandsInCarriesTheTagTheirRoleTakesOnce()
    {
        JsonObject somebody = new JsonObject();
        JsonObject keeper = new JsonObject { ["tags"] = new JsonArray("Role.Keeper.Night") };

        ActStandIns.Carry(somebody, "Role.Keeper");
        ActStandIns.Carry(somebody, "Role.Keeper");
        ActStandIns.Carry(keeper, "Role.Keeper");

        somebody["tags"]!.ToJsonString().Should().Be("[\"Role.Keeper\"]");
        keeper["tags"]!.ToJsonString().Should().Be("[\"Role.Keeper.Night\"]");
    }

    private static ActStandIn Make(string name, string kind) => new ActStandIn(name, new JsonObject { [kind] = new JsonObject() });
}
