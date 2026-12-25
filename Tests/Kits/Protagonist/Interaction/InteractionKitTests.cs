using System.Numerics;
using Straylight.Framework.Audio;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Kits.Interaction.Interactables;
using Straylight.Kits.Interaction.Locks;
using Straylight.Kits.Interaction.Toggles;

namespace Straylight.Kits.Interaction.Tests;

public sealed class InteractionKitTests : IDisposable
{
    private readonly InteractionKitTestsBuilder _builder = new InteractionKitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void APressOnTheThingInFrontDoesItsOfferAndAppliesItsEffects()
    {
        _builder.Build();
        _builder.Run();

        Entity focus = _builder.Interactions.GetFocus(_builder.Find(InteractionKitTestsBuilder.Ada));
        ReadOnlySpan<OfferView> offers = _builder.Interactions.GetOffers(_builder.Find(InteractionKitTestsBuilder.Ada));
        bool taken = _builder.Tap();

        focus.Should().Be(_builder.Find(InteractionKitTestsBuilder.Bell));
        offers.Length.Should().Be(1);
        offers[0].Display.Text.Should().Be("Ring");
        offers[0].CanDo.Should().BeTrue();
        taken.Should().BeTrue();
        _builder.Fact("Bell.Rung").Should().Be(1);
    }

    [Fact]
    public void TheNearestThingInFrontIsFocusedAndOneBehindIsNot()
    {
        _builder.WithBellAt(new Vector3(0, 0, -1)).Build();
        _builder.Run();

        Entity behind = _builder.Interactions.GetFocus(_builder.Find(InteractionKitTestsBuilder.Ada));
        _builder.Move(InteractionKitTestsBuilder.Bell, new Vector3(0.5f, 0, 2));
        _builder.Run();

        behind.IsNone.Should().BeTrue();
        _builder.Interactions.GetFocus(_builder.Find(InteractionKitTestsBuilder.Ada)).Should().Be(_builder.Find(InteractionKitTestsBuilder.Bell));
    }

    [Fact]
    public void AnOfferOutOfReachWaitsUntilTheInteractorComesNear()
    {
        _builder.WithBellAt(new Vector3(0, 0, 3)).Build();
        _builder.Run();

        bool taken = _builder.Interactions.Press(_builder.Find(InteractionKitTestsBuilder.Ada), _builder.Tag("Input.Use"));
        InteractionEvent told = _builder.Interactions.Events.AsSpan()[^1];
        _builder.Run();
        int before = _builder.Fact("Bell.Rung");
        _builder.Move(InteractionKitTestsBuilder.Ada, new Vector3(0, 0, 2));
        _builder.Run();

        taken.Should().BeTrue();
        before.Should().Be(0);
        _builder.Fact("Bell.Rung").Should().Be(1);
        _builder.Count(InteractionEventType.Succeeded).Should().Be(1);
        told.Type.Should().Be(InteractionEventType.Approach);
    }

    [Fact]
    public void AHoldLetGoEarlyEndsReleasedAndOneHeldLongEnoughSucceeds()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "gesture": "hold", "seconds": 0.5, "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """).Build();
        _builder.Run();
        Entity ada = _builder.Find(InteractionKitTestsBuilder.Ada);

        _builder.Tap();
        _builder.Run();
        InteractionEndType early = _builder.LastEnd();
        _builder.Interactions.Press(ada, _builder.Tag("Input.Use"));
        _builder.Run(0.3f);
        float progress = _builder.Interactions.GetOffers(ada)[0].Progress;
        _builder.Run(0.3f);

        early.Should().Be(InteractionEndType.Released);
        progress.Should().BeInRange(0.5f, 0.7f);
        _builder.Fact("Bell.Rung").Should().Be(1);
    }

    [Fact]
    public void AMashNeedsItsPressesInsideItsSeconds()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "gesture": "mash", "presses": 3, "seconds": 0.5, "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """).Build();
        _builder.Run();

        _builder.Tap();
        _builder.Run(0.6f);
        InteractionEndType slow = _builder.LastEnd();
        _builder.Tap();
        _builder.Tap();
        _builder.Tap();

        slow.Should().Be(InteractionEndType.TimedOut);
        _builder.Fact("Bell.Rung").Should().Be(1);
    }

    [Fact]
    public void AHoverOfferIsDoneByRestingTheFocusOnIt()
    {
        _builder.WithAda("\"interactor\": { \"definition\": \"Interactor.Person\", \"focus\": \"script\" }")
            .WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "gesture": "hover", "seconds": 0.2, "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """).Build();
        _builder.Run();
        int unfocused = _builder.Fact("Bell.Rung");

        _builder.Interactions.SetFocus(_builder.Find(InteractionKitTestsBuilder.Ada), _builder.Find(InteractionKitTestsBuilder.Bell));
        _builder.Run(0.3f);

        unfocused.Should().Be(0);
        _builder.Fact("Bell.Rung").Should().Be(1);
    }

    [Fact]
    public void AnOfferWhoseConditionsFailShowsWhatItNeedsOrHides()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "action": "Interaction.Action.Ring", "conditions": [ { "type": "fact", "fact": "Quest.Started", "failureText": { "key": "Needs.Quest", "text": "Not yet" } } ] },
              { "action": "Interaction.Action.Kick", "input": "Input.Kick", "hideWhenFailed": true, "conditions": [ { "type": "fact", "fact": "Quest.Started" } ] } ] }
            """).Build();
        _builder.Run();

        ReadOnlySpan<OfferView> offers = _builder.Interactions.GetOffers(_builder.Find(InteractionKitTestsBuilder.Ada));
        int shown = offers.Length;
        bool canDo = offers[0].CanDo;
        string needs = offers[0].Needs.Text;
        bool taken = _builder.Tap();

        shown.Should().Be(1);
        canDo.Should().BeFalse();
        needs.Should().Be("Not yet");
        taken.Should().BeFalse();
    }

    [Fact]
    public void UsesRunOutAndACooldownHoldsTheThingOff()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "cooldown": 0.5, "offers": [
              { "uses": 2, "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """).Build();
        _builder.Run();

        _builder.Tap();
        _builder.Tap();
        int cooled = _builder.Fact("Bell.Rung");
        _builder.Run(0.5f);
        _builder.Tap();
        _builder.Run(0.5f);
        _builder.Tap();

        cooled.Should().Be(1);
        _builder.Fact("Bell.Rung").Should().Be(2);
    }

    [Fact]
    public void AnInteractorOfAKindTheThingDoesNotTakeOrWhoseActionIsBlockedCannotDoIt()
    {
        _builder.WithData("Dog.sldata", """
            { "type": "interactor", "id": "Interactor.Dog", "kind": "Interactor.Dog", "blockedActions": [ "Interaction.Action.Kick" ] }
            """).WithAda("\"interactor\": { \"definition\": \"Interactor.Dog\", \"focus\": \"nearest\" }").WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [ { "action": "Interaction.Action.Kick", "effects": [ { "type": "addFact", "fact": "Bell.Kicked" } ] } ] }
            """).Build();
        _builder.Run();

        bool kicked = _builder.Tap();

        kicked.Should().BeFalse();
        _builder.Interactions.GetOffers(_builder.Find(InteractionKitTestsBuilder.Ada))[0].CanDo.Should().BeFalse();
    }

    [Fact]
    public void AThingBehindAWallIsNotFocusedWhenItIsOccluded()
    {
        _builder.WithBellAt(new Vector3(0, 0, 3)).WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "occluded": true, "offers": [ { } ] }
            """).Build();
        _builder.AddWall(new Vector3(0, 1, 1.5f), new Vector3(2, 2, 0.1f));
        _builder.Run();

        _builder.Interactions.GetFocus(_builder.Find(InteractionKitTestsBuilder.Ada)).IsNone.Should().BeTrue();
    }

    [Fact]
    public void AnInteractorsTagsAreItsOwnOnceAfterALoad()
    {
        _builder.Build();
        Tag keeper = _builder.Game.Tags.Get("Role.Keeper");

        _builder.Save();
        _builder.Load();

        _builder.Game.EntityTags.CountGrants(_builder.Find(InteractionKitTestsBuilder.Ada), keeper).Should().Be(1);
    }

    [Fact]
    public void ThePlayingInteractorCarriesItsGrantedTags()
    {
        _builder.Build();
        _builder.Run();

        _builder.Game.EntityTags.Has(_builder.Find(InteractionKitTestsBuilder.Ada), _builder.Tag("Role.Keeper")).Should().BeTrue();
    }

    [Fact]
    public void AKeyOfferUnlocksTheDoorWhoseOfferNeededItAndTheLockIsSaved()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "action": "Interaction.Action.Open", "effects": [ { "type": "setFact", "fact": "Door.Open" } ] },
              { "action": "Interaction.Action.Unlock", "input": "Input.Kick", "effects": [ { "type": "unlock" } ] } ] }
            """).WithBell("\"interactable\": { \"definition\": \"Interactable.Bell\" }, \"lock\": { \"locked\": false }").Build();
        _builder.Run();
        Entity door = _builder.Find(InteractionKitTestsBuilder.Bell);
        _builder.Interactions.Locks.SetLocked(door, true);

        _builder.Tap("Input.Kick");
        bool lockedAfterKey = _builder.Interactions.Locks.IsLocked(door);
        _builder.Save();
        _builder.Interactions.Locks.SetLocked(door, true);
        _builder.Load();

        lockedAfterKey.Should().BeFalse();
        _builder.Interactions.Locks.IsLocked(_builder.Find(InteractionKitTestsBuilder.Bell)).Should().BeFalse();
    }

    [Fact]
    public void AToggleTurnsToTheOtherSideAndAppliesThatSidesEffects()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "action": "Interaction.Action.Switch", "effects": [ { "type": "toggle" } ] } ] }
            """).WithBell("\"interactable\": { \"definition\": \"Interactable.Bell\" }, \"toggle\": { \"onEffects\": [ { \"type\": \"setFact\", \"fact\": \"Lamp.Lit\" } ], \"offEffects\": [ { \"type\": \"setFact\", \"fact\": \"Lamp.Lit\", \"value\": false } ] }").Build();
        _builder.Run();
        Entity lamp = _builder.Find(InteractionKitTestsBuilder.Bell);

        _builder.Tap();
        bool lit = _builder.Game.Facts.GetBool(_builder.Tag("Lamp.Lit"));
        bool on = _builder.Interactions.Toggles.IsOn(lamp);
        _builder.Tap();

        lit.Should().BeTrue();
        on.Should().BeTrue();
        _builder.Interactions.Toggles.IsOn(lamp).Should().BeFalse();
        _builder.Game.Facts.GetBool(_builder.Tag("Lamp.Lit")).Should().BeFalse();
        _builder.Write(lamp, "toggle").Should().Contain("onEffects");
    }

    [Fact]
    public void ALockAndAToggleMoveTheRulesNumberAsTheyChange()
    {
        _builder.WithBell("\"lock\": { \"locked\": true }, \"toggle\": { }").Build();
        _builder.Run();
        Entity bell = _builder.Find(InteractionKitTestsBuilder.Bell);
        RuleChanges changes = _builder.Game.RuleChanges;
        RuleContext context = _builder.Game.Flow.CreateContext(bell, bell);
        long start = changes.Number;

        _builder.Run();
        long calm = changes.Number;
        _builder.Kit.Interactions.Locks.SetLocked(bell, false);
        long unlocked = changes.Number;
        _builder.Kit.Interactions.Toggles.Set(bell, true, in context);

        calm.Should().Be(start);
        unlocked.Should().BeGreaterThan(calm);
        changes.Number.Should().BeGreaterThan(unlocked);
    }

    [Fact]
    public void TwoTogglesThatTurnEachOtherTurnOnceEach()
    {
        _builder.WithBell("\"toggle\": { \"onEffects\": [ { \"type\": \"toggle\" } ], \"offEffects\": [ { \"type\": \"toggle\" } ] }").Build();
        _builder.Run();
        Entity bell = _builder.Find(InteractionKitTestsBuilder.Bell);
        RuleContext context = _builder.Game.Flow.CreateContext(bell, bell);

        bool turned = _builder.Interactions.Toggles.Set(bell, true, in context);
        bool on = _builder.Interactions.Toggles.IsOn(bell);
        bool back = _builder.Interactions.Toggles.Set(bell, false, in context);

        turned.Should().BeTrue();
        on.Should().BeTrue();
        back.Should().BeTrue("it can be turned again once its effects were applied");
    }

    [Fact]
    public void TheGameIsHeardFromThePlayersEyes()
    {
        _builder.WithAda("\"interactor\": { \"definition\": \"Interactor.Person\", \"focus\": \"nearest\" }, \"player\": { }").WithSound().Build();
        Entity ada = _builder.Find(InteractionKitTestsBuilder.Ada);

        _builder.Run();

        AudioManager audio = _builder.Game.Audio!;
        audio.Listener.Should().Be(ada);
        audio.ListenerPosition.Should().Be(_builder.Game.Transforms.GetWorldPosition(ada) + new Vector3(0, 1.6f, 0));
    }

    [Theory]
    [InlineData("automatic")]
    [InlineData("hover")]
    public void AnOfferDoneByItselfIsDoneAgainOnlyOnceTheInteractorLeftAndCameBack(string gesture)
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "gesture": "GESTURE", "seconds": 0.2, "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """.Replace("GESTURE", gesture, StringComparison.Ordinal)).Build();

        _builder.Run(2);
        int stayed = _builder.Fact("Bell.Rung");
        _builder.Move(InteractionKitTestsBuilder.Ada, new Vector3(0, 0, -5));
        _builder.Run(1);
        _builder.Move(InteractionKitTestsBuilder.Ada, Vector3.Zero);
        _builder.Run(2);

        stayed.Should().Be(1);
        _builder.Fact("Bell.Rung").Should().Be(2);
    }

    [Fact]
    public void AnAutomaticOfferIsNotDoneAgainByTurningAwayAndBackWhileInReach()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "gesture": "automatic", "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """).Build();
        _builder.Run();

        _builder.Move(InteractionKitTestsBuilder.Bell, new Vector3(0, 0, -1));
        _builder.Run();
        Entity behind = _builder.Interactions.GetFocus(_builder.Find(InteractionKitTestsBuilder.Ada));
        _builder.Move(InteractionKitTestsBuilder.Bell, new Vector3(0, 0, 1));
        _builder.Run();

        behind.IsNone.Should().BeTrue();
        _builder.Fact("Bell.Rung").Should().Be(1);
    }

    [Fact]
    public void AnAutomaticOfferDoneBeforeASaveIsNotDoneAgainByLoadingItInReach()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "gesture": "automatic", "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """).Build();
        _builder.Run(1);
        _builder.Save();

        _builder.Load();
        _builder.Run(1);
        int stayed = _builder.Fact("Bell.Rung");
        _builder.Move(InteractionKitTestsBuilder.Ada, new Vector3(0, 0, -5));
        _builder.Run(1);
        _builder.Move(InteractionKitTestsBuilder.Ada, Vector3.Zero);
        _builder.Run(1);

        stayed.Should().Be(1);
        _builder.Fact("Bell.Rung").Should().Be(2);
    }

    [Fact]
    public void AThingWhoseInteractorIsGoneHalfWayIsFreeAgainAndTheEndIsTold()
    {
        _builder.WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "action": "Interaction.Action.Ring", "gesture": "hold", "seconds": 0.5, "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """).WithEntries("""
            { "id": "00000000000000a2", "name": "Bo", "transform": { "position": [0, 0, 0] }, "interactor": { "definition": "Interactor.Person", "focus": "nearest" } },
            """).Build();
        _builder.Run();
        Entity ada = _builder.Find(InteractionKitTestsBuilder.Ada);
        Entity bo = _builder.Find("00000000000000a2");
        Entity bell = _builder.Find(InteractionKitTestsBuilder.Bell);
        Tag use = _builder.Tag("Input.Use");

        _builder.Interactions.Request(ada, bell, use);
        _builder.Run(0.2f);
        bool taken = _builder.Interactions.Request(bo, bell, use);
        _builder.Game.Entities.Destroy(ada);
        _builder.Run(0.04f);
        InteractionEndType end = _builder.LastEnd();
        bool free = _builder.Interactions.Request(bo, bell, use);
        _builder.Run(1);

        taken.Should().BeFalse();
        end.Should().Be(InteractionEndType.Removed);
        free.Should().BeTrue();
        _builder.Fact("Bell.Rung").Should().Be(1);
    }

    [Theory]
    [InlineData(3.5f)]
    [InlineData(-3.5f)]
    public void AThingAFloorAboveOrBelowIsNeitherFocusedNorDone(float height)
    {
        _builder.WithBellAt(new Vector3(0, height, 1)).Build();
        _builder.Run();
        Entity ada = _builder.Find(InteractionKitTestsBuilder.Ada);
        Entity bell = _builder.Find(InteractionKitTestsBuilder.Bell);

        _builder.Interactions.Request(ada, bell, _builder.Tag("Input.Use"));
        _builder.Run();

        _builder.Interactions.GetFocus(ada).IsNone.Should().BeTrue();
        _builder.Fact("Bell.Rung").Should().Be(0);
    }

    [Fact]
    public void AWideThingIsReachedAtItsNearestSide()
    {
        _builder.WithBellAt(new Vector3(3, 0, 1)).WithBell("\"rigidBody\": { \"kind\": \"static\", \"shape\": { \"box\": [7, 1, 0.5] } }, \"interactable\": { \"definition\": \"Interactable.Bell\" }").Build();
        _builder.Run();

        Entity focus = _builder.Interactions.GetFocus(_builder.Find(InteractionKitTestsBuilder.Ada));
        _builder.Tap();

        focus.Should().Be(_builder.Find(InteractionKitTestsBuilder.Bell));
        _builder.Fact("Bell.Rung").Should().Be(1);
    }

    [Fact]
    public void AHoldAskedForGoesOnToItsEndWithNoKeyDown()
    {
        _builder.WithBellAt(new Vector3(0, 0, 3)).WithBellData("""
            { "type": "interactable", "id": "Interactable.Bell", "offers": [
              { "gesture": "hold", "seconds": 0.5, "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
            """).Build();
        _builder.Run();

        _builder.Tap();
        _builder.Move(InteractionKitTestsBuilder.Ada, new Vector3(0, 0, 2));
        _builder.Run(0.7f);

        _builder.Fact("Bell.Rung").Should().Be(1);
        _builder.LastEnd().Should().Be(InteractionEndType.Succeeded);
    }

    [Fact]
    public void RulesLockUnlockAndAskOfTheTargetWhenTheyNameNoThing()
    {
        _builder.WithBell("\"lock\": { \"locked\": true }, \"toggle\": { }").Build();
        _builder.Run();
        Entity bell = _builder.Find(InteractionKitTestsBuilder.Bell);

        bool locked = _builder.Ask("{ \"type\": \"" + LockedCondition.Name + "\" }", bell);
        _builder.Apply("{ \"type\": \"" + SetLockedEffect.UnlockName + "\" }", bell);
        bool afterUnlock = _builder.Ask("{ \"type\": \"" + LockedCondition.Name + "\" }", bell);
        bool off = _builder.Ask("{ \"type\": \"" + ToggledCondition.Name + "\" }", bell);
        _builder.Apply("{ \"type\": \"" + ToggleEffect.Name + "\" }", bell);
        bool on = _builder.Ask("{ \"type\": \"" + ToggledCondition.Name + "\" }", bell);
        _builder.Apply("{ \"type\": \"" + SetLockedEffect.LockName + "\" }", bell);

        locked.Should().BeTrue();
        afterUnlock.Should().BeFalse();
        off.Should().BeFalse();
        on.Should().BeTrue();
        _builder.Kit.Interactions.Locks.IsLocked(bell).Should().BeTrue();
    }

    [Theory]
    [InlineData(true, 1, 0, InteractionEndType.Succeeded)]
    [InlineData(false, 0, 1, InteractionEndType.RequirementFailed)]
    public void AnOffersCheckIsRolledOnceItIsDoneAndSaysWhichEffectsFollow(bool passes, int rung, int kicked, InteractionEndType end)
    {
        using InteractionKitTestsBuilder builder = new InteractionKitTestsBuilder();
        FixedRoller roller = new FixedRoller();
        roller.Passes = passes;
        builder.WithBellData(WithCheck).Build();
        builder.Game.Rules.Checks = roller;
        builder.Run();
        Tag check = builder.Interactions.GetOffers(builder.Find(InteractionKitTestsBuilder.Ada))[0].Check;
        int before = roller.Rolls;

        builder.Tap();
        builder.Run();

        check.Should().Be(builder.Tag("Quest.Started"));
        before.Should().Be(0, "showing an offer rolls nothing");
        roller.Rolls.Should().Be(1);
        builder.Fact("Bell.Rung").Should().Be(rung);
        builder.Fact("Bell.Kicked").Should().Be(kicked);
        builder.LastEnd().Should().Be(end);
    }

    [Fact]
    public void AnOfferWhoseCheckIsShutCantBeDoneAndSaysWhatItNeeds()
    {
        using InteractionKitTestsBuilder builder = new InteractionKitTestsBuilder();
        FixedRoller roller = new FixedRoller();
        roller.IsShut = true;
        builder.WithBellData(WithCheck).Build();
        builder.Game.Rules.Checks = roller;
        builder.Run();

        builder.Tap();
        builder.Run();

        OfferView view = builder.Interactions.GetOffers(builder.Find(InteractionKitTestsBuilder.Ada))[0];
        view.CanDo.Should().BeFalse();
        view.Needs.Text.Should().Be("Better hands");
        roller.Rolls.Should().Be(0);
        builder.Fact("Bell.Rung").Should().Be(0);
    }

    private const string WithCheck = """
        { "type": "interactable", "id": "Interactable.Bell", "offers": [
          { "action": "Interaction.Action.Ring", "display": { "key": "Bell.Ring", "text": "Ring" }, "check": "Quest.Started", "needs": { "key": "Bell.Hands", "text": "Better hands" },
            "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ], "failedEffects": [ { "type": "addFact", "fact": "Bell.Kicked" } ] } ] }
        """;
}
