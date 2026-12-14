using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Scenes;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Scenes;

public sealed class SceneTravelTests : IDisposable
{
    private const string Street = SceneTravelTestsBuilder.Street;
    private const string Cellar = SceneTravelTestsBuilder.Cellar;

    private static readonly Tag FoundKey = new("Found.Key");

    private readonly SceneTravelTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void TravellingReplacesTheSceneLoadedWithTheNextOneStarted()
    {
        SceneTravel travel = _builder.Build().Travel;
        travel.Travel(Street);

        travel.Travel(Cellar);

        travel.Current.Should().Be(Cellar);
        _builder.Find("Crate").Should().Be(Entity.Null);
        Entity barrel = _builder.Find("Barrel");
        _builder.Game.World.Has<Active>(barrel).Should().BeTrue();
    }

    [Fact]
    public void TravellersStandAtTheEntryNamed()
    {
        SceneTravel travel = _builder.Build().Travel;
        travel.Travel(Street);

        travel.Travel(Cellar, entry: "Stairs");

        _builder.TransformOf("Fox").Position.Should().Be(new Vector3(9, -3, 0));
        _builder.TransformOf("Fox").Rotation.Should().Be(new Quaternion(0, 1, 0, 0));
    }

    [Fact]
    public void ARequestedTravelWaitsForTheNextTick()
    {
        SceneTravel travel = _builder.Build().Travel;
        travel.Travel(Street);

        travel.Request(Cellar);
        string? before = travel.Current;
        _builder.Tick();

        before.Should().Be(Street);
        travel.Current.Should().Be(Cellar);
    }

    [Fact]
    public void AScenesEntitiesAreAsTheyWereLeftWhenTheGameComesBack()
    {
        SceneTravel travel = _builder.Build().Travel;
        travel.Travel(Street);
        _builder.TransformOf("Crate").Position = new Vector3(5, 0, 0);
        _builder.Destroy("Key");

        travel.Travel(Cellar);
        travel.Travel(Street);

        _builder.TransformOf("Crate").Position.Should().Be(new Vector3(5, 0, 0));
        _builder.Find("Key").Should().Be(Entity.Null);
    }

    [Fact]
    public void ALoadInTheSameSessionBringsBackWhatWasDestroyedAfterTheSave()
    {
        _builder.Build();
        _builder.Travel.Travel(Street);
        _builder.Saves.Save("Slot1");
        _builder.Destroy("Key");
        _builder.TransformOf("Crate").Position = new Vector3(5, 0, 0);

        bool loaded = _builder.Saves.Load("Slot1");

        loaded.Should().BeTrue();
        _builder.Find("Key").Should().NotBe(Entity.Null);
        _builder.TransformOf("Crate").Position.Should().Be(new Vector3(1, 0, 0));
    }

    [Fact]
    public void ALoadTravelsBackToTheSceneTheSaveWasMadeIn()
    {
        _builder.Build();
        _builder.Travel.Travel(Street);
        _builder.Saves.Save("Slot1");
        _builder.Travel.Travel(Cellar);

        _builder.Saves.Load("Slot1");

        _builder.Travel.Current.Should().Be(Street);
        _builder.Find("Crate").Should().NotBe(Entity.Null);
        _builder.Find("Barrel").Should().Be(Entity.Null);
    }

    [Fact]
    public void ASaveKeepsTheScenesLeftAsTheyWereLeft()
    {
        _builder.Build();
        _builder.Travel.Travel(Street);
        _builder.TransformOf("Crate").Position = new Vector3(5, 0, 0);
        _builder.Travel.Travel(Cellar);
        _builder.Saves.Save("Slot1");
        _builder.Travel.Travel(Street);
        _builder.TransformOf("Crate").Position = new Vector3(8, 0, 0);
        _builder.Travel.Travel(Cellar);

        _builder.Saves.Load("Slot1");
        _builder.Travel.Travel(Street);

        _builder.TransformOf("Crate").Position.Should().Be(new Vector3(5, 0, 0));
    }

    [Fact]
    public void TravellersTakeWhatTheyCarryToTheNextScene()
    {
        _builder.Build();
        _builder.Game.SaveStates.AddComponent("purse", SceneTravelTestsJsonContext.Default.Purse);
        _builder.Game.Spawner.Register("purse", SceneTravelTestsJsonContext.Default.Purse);
        _builder.Travel.Travel(Street);
        Entity fox = _builder.Find("Fox");
        _builder.Game.World.Add(fox, new Purse { Coins = 12 });

        _builder.Travel.Travel(Cellar, entry: "Stairs");

        Entity arrived = _builder.Find("Fox");
        _builder.Game.World.Get<Purse>(arrived).Coins.Should().Be(12);
        _builder.TransformOf("Fox").Position.Should().Be(new Vector3(9, -3, 0), "the entry places it, not where it stood");
    }

    [Fact]
    public void ANewGameForgetsTheGameBeforeAndStartsItsSceneAsTheSceneHasIt()
    {
        _builder.Build();
        _builder.Travel.Travel(Street);
        _builder.TransformOf("Crate").Position = new Vector3(5, 0, 0);
        _builder.Destroy("Key");
        _builder.Travel.Travel(Cellar);
        _builder.Game.Facts.SetFact(FoundKey, 1);

        _builder.Saves.StartNew(Street);
        Vector3 crate = _builder.TransformOf("Crate").Position;
        Entity key = _builder.Find("Key");
        Vector3 fox = _builder.TransformOf("Fox").Position;
        _builder.Travel.Travel(Cellar);
        _builder.Travel.Travel(Street);

        _builder.Travel.Current.Should().Be(Street);
        crate.Should().Be(new Vector3(1, 0, 0));
        key.Should().NotBe(Entity.Null);
        fox.Should().Be(new Vector3(3, 0, 0), "a new game carries no traveller over from the game before");
        _builder.Game.Facts.IsFactDefined(FoundKey).Should().BeFalse();
        _builder.TransformOf("Crate").Position.Should().Be(new Vector3(1, 0, 0), "the street left before the new game is forgotten");
    }

    [Fact]
    public void ANewGameIsReadInAsALoadOfNothingAndItsPlayTimeStartsAtNothing()
    {
        _builder.Build();
        _builder.Travel.Travel(Street);
        _builder.Tick();
        _builder.Tick();
        int loadings = 0;
        int loads = 0;
        _builder.Saves.Loading += _ => loadings++;
        _builder.Saves.Loaded += _ => loads++;

        _builder.Saves.StartNew(Cellar);

        loadings.Should().Be(1);
        loads.Should().Be(1);
        _builder.Travel.Current.Should().Be(Cellar);
        _builder.Saves.PlayTime.Should().Be(TimeSpan.Zero);
        _builder.Saves.LastLoaded.Should().BeNull();
    }
}
