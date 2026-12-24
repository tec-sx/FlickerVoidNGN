using Straylight.Framework.Texts;
using Straylight.Framework.UI.Notes;

namespace Straylight.Framework.UI.Tests.Notes;

/// <summary>Notes show the oldest first, each leaving after its time on show.</summary>
public sealed class NoteQueueTests
{
    private static readonly LocalizedText Bell = new LocalizedText("Note.Bell", "The bell rang", null);
    private static readonly LocalizedText Lantern = new LocalizedText("Note.Lantern", "The lantern is lit", null);
    private static readonly LocalizedText Cart = new LocalizedText("Note.Cart", "The cart left", null);
    private static readonly LocalizedText Taken = new LocalizedText("Note.Taken", "TAKEN", null);

    [Fact]
    public void NotesShowTheOldestFirstAndLeaveAfterTheirTime()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();

        notes.Post(Bell, "Bell", 1);
        builder.Game.Frame();
        notes.Post(Lantern, Taken, null, 3);
        builder.Game.Frame();

        notes.Notes.Should().HaveCount(2);
        notes.Notes[0].Text.Should().Be(Bell);
        notes.Notes[0].Icon.Should().Be("Bell");
        notes.Notes[0].Word.IsEmpty.Should().BeTrue();
        notes.Notes[1].Text.Should().Be(Lantern);
        notes.Notes[1].Word.Should().Be(Taken);
        builder.Game.Run(1);
        notes.Notes.Should().ContainSingle().Which.Text.Should().Be(Lantern);
    }

    [Fact]
    public void ANoteBeyondThoseShownPushesTheOldestOut()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();
        notes.Most.Should().Be(3);
        notes.Post(Bell, null, 5);
        notes.Post(Lantern, null, 5);
        notes.Post(Cart, null, 5);

        notes.Most = 2;
        notes.Notes.Select(static note => note.Text).Should().Equal(Lantern, Cart);
        notes.Post(Bell, null, 5);

        notes.Notes.Select(static note => note.Text).Should().Equal(Cart, Bell);
    }

    [Fact]
    public void NotesWaitWhileTheyAreHeld()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();
        notes.Post(Bell, null, 1);

        notes.IsHeld = true;
        builder.Game.Run(2);
        int waited = notes.Notes.Count;
        notes.IsHeld = false;
        builder.Game.Run(1.1f);

        waited.Should().Be(1);
        notes.Notes.Should().BeEmpty();
    }

    [Fact]
    public void ClearingTakesEveryNoteOff()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();
        notes.Post(Bell, null, 5);
        notes.Post(Lantern, null, 5);

        notes.Clear();

        notes.Notes.Should().BeEmpty();
    }

    [Fact]
    public void ANoteNeedsTimeAndAtLeastOneShows()
    {
        using NoteQueueTestsBuilder builder = new NoteQueueTestsBuilder();
        NoteQueue notes = builder.Build();

        Action timeless = () => notes.Post(Bell, null, 0);
        Action none = () => notes.Most = 0;

        timeless.Should().Throw<ArgumentOutOfRangeException>();
        none.Should().Throw<ArgumentOutOfRangeException>();
    }
}
