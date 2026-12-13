using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Debug.Tests;

public sealed class FactsWindowTests
{
    [Fact]
    public void GroupsFactsByTheirRootWithTheAppsFirst()
    {
        Dictionary<Tag, int> facts = new()
        {
            [new Tag("Quest.Cellar")] = 1,
            [new Tag("App.Pause.Hub")] = 1,
            [new Tag("Found.CellarKey")] = 1,
            [new Tag("App.Input.Context.Hub")] = 1,
        };

        IReadOnlyList<FactsWindow.FactGroup> groups = FactsWindow.Group(facts, string.Empty);

        groups.Select(group => group.Root).Should().Equal("App", "Found", "Quest");
        groups[0].Facts.Select(fact => fact.Key.Name).Should().Equal("App.Input.Context.Hub", "App.Pause.Hub");
    }

    [Fact]
    public void ShowsOnlyTheFactsWhoseNamesHoldTheFilter()
    {
        Dictionary<Tag, int> facts = new()
        {
            [new Tag("Quest.Cellar")] = 1,
            [new Tag("App.Pause.Hub")] = 1,
            [new Tag("Found.CellarKey")] = 1,
        };

        IReadOnlyList<FactsWindow.FactGroup> groups = FactsWindow.Group(facts, "cellar");

        groups.SelectMany(group => group.Facts).Select(fact => fact.Key.Name).Should().BeEquivalentTo("Quest.Cellar", "Found.CellarKey");
    }
}
