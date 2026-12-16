using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Core.Setups.Motions;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Rules;

using B = Straylight.Editor.Core.Tests.Setups.Motions.SetupMotionMapViewModelTestsBuilder;

namespace Straylight.Editor.Core.Tests.Setups.Motions;

public sealed class SetupMotionMapViewModelTests
{
    private readonly SetupMotionMapViewModelTestsBuilder _builder = new();

    [Fact]
    public void ListsEachMotionOfTheStackWithItsEntriesTheTopMapFirst()
    {
        SetupMotionMapViewModel map = _builder.Build();

        map.Motions.Select(static motion => (motion.Name, motion.Count)).Should().Equal(("Idle", 5), ("Move", 3), ("Use.Door", 2));
        map.Motions[0].Entries.Select(static entry => (entry.Name, entry.From)).Should().Equal(
            ("Idle_Lantern_Wary", "Protagonist.slmotions"),
            ("Idle_Lantern", "Humanoid.slmotions"),
            ("Idle_Wary", "Humanoid.slmotions"),
            ("Idle_Hurt", "Humanoid.slmotions"),
            ("Idle", "Humanoid.slmotions"));
        MotionEntryRow lantern = map.Motions[0].Entries[0];
        lantern.Tags.Should().Equal("Carry.Lantern", "Mood.Wary");
        lantern.Plays.Should().Be("Idle/Idle_Lantern_Wary.slclip");
        lantern.Kind.Should().Be("Clip");
        map.Motions[0].Entries[4].IsDefault.Should().BeTrue();
        map.Motions[1].Entries[0].Kind.Should().Be("Blend space");
        map.Motions[2].Entries[0].Plays.Should().Be("Timelines/Use.Door_OneHand");
        map.Motions[2].Entries[0].Kind.Should().Be("Timeline");
    }

    [Fact]
    public void MarksTheWinnersForThePreviewTagsAndWhatNeedsOtherTags()
    {
        SetupMotionMapViewModel map = _builder.Build();

        map.AddPreviewTag("Carry.Lantern");
        map.AddPreviewTag("Mood.Wary");

        Winners(map).Should().Equal("Idle_Lantern_Wary", "Locomotion_Lantern", "Use.Door_OneHand");
        map.Motions[0].Entries.Single(static entry => entry.Name == "Idle_Hurt").IsCandidate.Should().BeFalse();
        map.Motions[0].Entries.Single(static entry => entry.Name == "Idle_Wary").IsCandidate.Should().BeTrue();

        map.RemovePreviewTag("Mood.Wary");
        Winners(map).Should().Equal("Idle_Lantern", "Locomotion_Lantern", "Use.Door_OneHand");

        map.MarksWinners = false;
        Winners(map).Should().BeEmpty();
    }

    [Fact]
    public void FiltersByMotionEntryTagOrFile()
    {
        SetupMotionMapViewModel map = _builder.Build();

        map.Filter = "hurt";
        map.Motions.Select(static motion => motion.Name).Should().Equal("Idle", "Move");
        map.Motions[1].Entries.Select(static entry => entry.Name).Should().Equal("Locomotion_Hurt");

        map.Filter = "Move";
        map.Motions.Should().ContainSingle().Which.Entries.Should().HaveCount(3);

        map.Filter = "Mood.Wary";
        map.Motions.Single().Entries.Select(static entry => entry.Name).Should().Equal("Idle_Lantern_Wary", "Idle_Wary");
    }

    [Fact]
    public void ShowsTheSelectedEntrysCandidatesAndWhoAsksForItsMotion()
    {
        SetupMotionMapViewModel map = _builder.Build();
        map.AddPreviewTag("Carry.Lantern");
        map.AddPreviewTag("Mood.Wary");

        map.Select("Idle", "Idle_Wary");

        map.EntryTitle.Should().Be("Idle_Wary");
        map.EntrySubtitle.Should().Be("Idle · Humanoid.slmotions");
        map.EntryWins.Should().BeFalse();
        map.EntryKind.Should().Be("Clip, 4.20 s, loop");
        map.Candidates.Select(static candidate => (candidate.Name, candidate.Note, candidate.IsWinner, candidate.IsCandidate)).Should().Equal(
            ("Idle_Lantern_Wary", "2 tags", true, true),
            ("Idle_Lantern", "1 tag", false, true),
            ("Idle_Wary", "1 tag", false, true),
            ("Idle", "default", false, true),
            ("Idle_Hurt", "needs Injury.Leg", false, false));
        map.AskedFor.Select(static asker => (asker.Name, asker.Kind)).Should().Equal(("FullBody · Idle", "state"), ("Residents.Rest", "C#"));
        _builder.Statuses[^1].Should().Be("Idle with Carry.Lantern and Mood.Wary plays Idle_Lantern_Wary");
    }

    [Fact]
    public void EditsTheSelectedEntryInItsMap()
    {
        SetupMotionMapViewModel map = _builder.Build();
        map.Select("Idle", "Idle_Wary");

        map.EntryName = "Idle_Watchful";
        map.AddEntryTag("Place.Street");
        map.RemoveEntryTag("Mood.Wary");
        map.EntryBlendIn = "0.25";
        map.PlaysPicker.Choose("Characters/Idle/Idle.slclip");

        MotionEntry entry = _builder.Base.Motions["Idle"][1];
        entry.Name.Should().Be("Idle_Watchful");
        entry.Tags.Should().Equal(SetupTags.Get("Place.Street"));
        entry.BlendIn.Should().Be(0.25f);
        entry.Plays.Should().Be("Characters/Idle/Idle.slclip");

        map.PlaysPicker.Choose("Timelines/Use.Door");
        entry.Timeline.Should().Be("Use.Door");
        entry.Plays.Should().BeEmpty();
        map.EntryBlendIn = "";
        entry.BlendIn.Should().BeNull();

        map.EntryMotion = "Move";
        _builder.Base.Motions["Idle"].Should().NotContain(entry);
        _builder.Base.Motions["Move"][^1].Should().BeSameAs(entry);
        map.SelectedEntry!.Motion.Should().Be("Move");
        _builder.Maps.Edits.Should().OnlyContain(static path => path == B.Humanoid).And.HaveCount(8);
    }

    [Fact]
    public void RefusesANameAnotherEntryOfTheMotionHas()
    {
        SetupMotionMapViewModel map = _builder.Build();
        map.Select("Idle", "Idle_Wary");

        map.EntryName = "Idle";

        _builder.Base.Motions["Idle"][1].Name.Should().Be("Idle_Wary");
        _builder.Maps.Edits.Should().BeEmpty();
    }

    [Fact]
    public void AddsMotionsAndEntriesToTheTopMapAndRemovesEntries()
    {
        SetupMotionMapViewModel map = _builder.Build();

        map.AddMotion("Sit.Chair");
        _builder.Top.Motions["Sit.Chair"].Single().Name.Should().Be("Sit.Chair");
        map.SelectedEntry!.Name.Should().Be("Sit.Chair");

        map.AddEntry("Idle");
        _builder.Top.Motions["Idle"].Select(static entry => entry.Name).Should().Equal("Idle_Lantern_Wary", "Idle_2");
        map.SelectedEntry!.Name.Should().Be("Idle_2");

        map.RemoveEntry(map.SelectedEntry);
        _builder.Top.Motions["Idle"].Should().ContainSingle();
        map.SelectedEntry.Should().BeNull();
        map.Motions.Select(static motion => motion.Name).Should().Equal("Idle", "Move", "Use.Door", "Sit.Chair");
    }

    [Fact]
    public void EditsTheStackOfMapsTheSetupPreviewsWith()
    {
        SetupMotionMapViewModel map = _builder.Build();
        _builder.Maps.Files["Characters/Guard.slmotions"] = new MotionMapFile { Motions = { ["Idle"] = [new MotionEntry { Name = "Guard_Idle" }] } };

        map.Maps.Select(static row => (row.Name, row.Count)).Should().Equal(("Protagonist.slmotions", 2), ("Humanoid.slmotions", 8));
        map.MapPicker.Choose("Characters/Guard.slmotions");
        map.Maps[0].Name.Should().Be("Guard.slmotions");
        map.MoveMap(map.Maps[0], 2);
        map.RemoveMap(map.Maps[1]);

        _builder.Setup.PreviewMotions.Should().Equal(B.Protagonist, "Characters/Guard.slmotions");
        _builder.SetupEdits.Should().Be(3);
        map.Motions.Select(static motion => motion.Name).Should().Equal("Idle", "Use.Door");
        map.Motions[0].Entries.Select(static entry => entry.Name).Should().Equal("Idle_Lantern_Wary", "Guard_Idle");
    }

    [Fact]
    public void PreviewsWithTheLiveCharactersTagsWhileFollowingIt()
    {
        SetupMotionMapViewModel map = _builder.Build();
        map.AddPreviewTag("Carry.Lantern");

        map.ShowLive(["Injury.Leg"]);
        map.PreviewTags.Should().Equal("Carry.Lantern");

        map.UsesLiveTags = true;
        map.ShowLive(["Injury.Leg"]);

        map.PreviewTags.Should().Equal("Injury.Leg");
        Winners(map).Should().Equal("Idle_Hurt", "Locomotion_Hurt", "Use.Door");
    }

    [Fact]
    public void GivesTheStackItPreviewsWithToTheOtherViews()
    {
        SetupMotionMapViewModel map = _builder.Build();

        MotionStack stack = map.Stack;

        stack.Maps.Should().Equal(_builder.Top, _builder.Base);
    }

    private static List<string> Winners(SetupMotionMapViewModel map)
    {
        return [.. map.Motions.SelectMany(static motion => motion.Entries).Where(static entry => entry.IsWinner).Select(static entry => entry.Name)];
    }
}
