using System;
using System.Collections.Generic;
using System.ComponentModel;
using AwesomeAssertions;
using Straylight.Framework.Interface.UI.Hud;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Tests.Hud;

/// <summary>Notes show the oldest first in slots filled in place, each leaving after its time of the HUD showing, in the chosen language.</summary>
public sealed class NoteQueueTests
{
    private static readonly LocalizedText Bell = new LocalizedText("Note.Bell", "The bell rang", null);
    private static readonly LocalizedText Lantern = new LocalizedText("Note.Lantern", "The lantern is lit", null);
    private static readonly LocalizedText Cart = new LocalizedText("Note.Cart", "The cart left", null);
    private static readonly LocalizedText Taken = new LocalizedText("Note.Taken", "TAKEN", null);

    [Fact]
    public void ANoteCanSayWhatHappenedBesideWhatItIsAbout()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();

        notes.Post(Lantern, Taken, "Item", 2);
        notes.Post(Bell, null, 2);

        notes.Slots[0].Text.Should().Be("The lantern is lit");
        notes.Slots[0].Word.Should().Be("TAKEN");
        notes.Slots[1].Word.Should().BeEmpty("a note with no word says none");
    }

    [Fact]
    public void NotesShowTheOldestFirstAndLeaveAfterTheirTime()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();

        notes.Post(Bell, "Bell", 1);
        builder.Game.Frame();
        notes.Post(Lantern, null, 3);
        builder.Game.Frame();

        notes.Slots.Count.Should().Be(3, "three are shown unless set");
        notes.Slots[0].Text.Should().Be("The bell rang");
        notes.Slots[0].Icon.Should().Be("Bell");
        notes.Slots[1].Text.Should().Be("The lantern is lit");
        notes.Slots[2].IsShown.Should().BeFalse();
        notes.Count.Should().Be(2);

        builder.Game.Run(1);

        notes.Slots[0].Text.Should().Be("The lantern is lit");
        notes.Slots[0].Icon.Should().BeNull();
        notes.Slots[1].IsShown.Should().BeFalse();
        notes.Count.Should().Be(1);
    }

    [Fact]
    public void ANoteBeyondThoseShownPushesTheOldestOutAndTheSlotsAreKept()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();
        notes.Shown = 2;
        Note first = notes.Slots[0];

        notes.Post(Bell, null, 5);
        notes.Post(Lantern, null, 5);
        notes.Post(Cart, null, 5);

        notes.Slots.Count.Should().Be(2);
        notes.Slots[0].Should().BeSameAs(first);
        notes.Slots[0].Text.Should().Be("The lantern is lit");
        notes.Slots[1].Text.Should().Be("The cart left");
        notes.Count.Should().Be(2);
    }

    [Fact]
    public void NotesWaitWhileTheHudIsHidden()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();
        notes.Post(Bell, null, 1);

        builder.Game.UI.Hud.IsVisible = false;
        builder.Game.Run(2);
        bool waited = notes.Slots[0].IsShown;
        builder.Game.UI.Hud.IsVisible = true;
        builder.Game.Run(1.1f);

        waited.Should().BeTrue();
        notes.Slots[0].IsShown.Should().BeFalse();
    }

    [Fact]
    public void NotesFollowTheLanguage()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();
        Dictionary<string, string> french = new Dictionary<string, string>();
        french.Add("Note.Bell", "La cloche a sonné");
        builder.Game.Game.Texts.Add(new StringTable("fr", french));
        notes.Post(Bell, null, 5);

        builder.Game.Game.Engine.Configuration.FindVariable(TextManager.CultureVariable)!.Set("fr");

        notes.Slots[0].Text.Should().Be("La cloche a sonné");
    }

    [Fact]
    public void ASlotTellsItsBindingsOnlyWhatChanged()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();
        List<string> told = new List<string>();
        notes.Slots[0].PropertyChanged += (object? sender, PropertyChangedEventArgs changed) => told.Add(changed.PropertyName!);

        notes.Post(Bell, null, 5);
        int posted = told.Count;
        builder.Game.Run(1);

        posted.Should().Be(2, "its text and that it shows; it had no icon before either");
        told.Count.Should().Be(2, "time going by changes nothing a binding reads");
    }

    [Fact]
    public void ClearingTakesEveryNoteOff()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();
        notes.Post(Bell, null, 5);
        notes.Post(Lantern, null, 5);

        notes.Clear();

        notes.Count.Should().Be(0);
        notes.Slots[0].IsShown.Should().BeFalse();
        notes.Slots[1].IsShown.Should().BeFalse();
    }

    [Fact]
    public void ANoteNeedsTimeAndThereIsAlwaysASlot()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();

        Action timeless = () => notes.Post(Bell, null, 0);
        Action none = () => notes.Shown = 0;

        timeless.Should().Throw<ArgumentOutOfRangeException>();
        none.Should().Throw<ArgumentOutOfRangeException>();
    }
}
