namespace FlickerVoid.Architecture.Tests.Layers;

public sealed class LayerMapTests
{
    [Fact]
    public void ReadsLayersKitsPlacesAndKnownCrossings()
    {
        const string Json = """
            {
              "layers": {
                "foundation": { "uses": [ "foundation" ], "about": "Off the tree." },
                "kit": { "uses": [ "foundation", "kit" ], "kits": true, "about": "Kit material." }
              },
              "kits": {
                "Objects": { "node": "Gameplay/World", "needs": [] },
                "Protagonist": { "node": "Gameplay/Protagonist", "needs": [ "Objects" ] }
              },
              "tests": { "uses": [ "tools" ] },
              "projects": {
                "Source/Engine/Runtime/FlickerVoid.Engine.Runtime.csproj": { "layer": "foundation" },
                "Source/Engine/Inventory/FlickerVoid.Engine.Inventory.csproj": { "layer": "kit", "kit": "Protagonist", "note": "Items." }
              },
              "known": [
                { "from": "a.csproj", "to": "b.csproj", "reason": "Moves in step 4." }
              ]
            }
            """;

        LayerMap map = LayerMap.Parse(Json);

        map.Layers["kit"].Uses.Should().BeEquivalentTo("foundation", "kit");
        map.Layers["kit"].HoldsKits.Should().BeTrue();
        map.Layers["foundation"].HoldsKits.Should().BeFalse();
        map.TestUses.Should().BeEquivalentTo("tools");
        map.Kits["Protagonist"].Should().BeEquivalentTo("Objects");
        map.Kits["Objects"].Should().BeEmpty();
        map.Places["Source/Engine/Inventory/FlickerVoid.Engine.Inventory.csproj"].Should().Be(new ProjectPlace("kit", "Protagonist"));
        map.Places["Source/Engine/Runtime/FlickerVoid.Engine.Runtime.csproj"].Should().Be(new ProjectPlace("foundation", null));
        map.Known.Should().Equal(new KnownCrossing("a.csproj", "b.csproj", "Moves in step 4."));
    }
}
