using System.ComponentModel.DataAnnotations;
using System.Numerics;


namespace Straylight.Editor.Music.Files;

/// <summary>
/// A named, coloured region of an arrangement's bars that loops until another cue is asked for, as a part of a song: the street,
/// the inn. A change leaves it on its next <see cref="Leave"/> line and enters the next cue at its start or at the same place.
/// </summary>
public sealed class MusicCue
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The colour the editor draws it in; the game does not read it.</summary>
    public Vector3 Color { get; set; } = new(0.55f, 0.45f, 0.85f);

    /// <summary>The bar it starts on, counted from 1.</summary>
    [Range(1, 4096)]
    public double Bar { get; set; } = 1;

    [Range(0.25, 4096)]
    public double Bars { get; set; } = 4;

    /// <summary>Tags that ask for it: the most recently asked cue plays, and with none asked the arrangement's first.</summary>
    public List<Tag> Triggers { get; set; } = [];

    /// <summary>The line a change leaves it on.</summary>
    public MusicCueLeave Leave { get; set; } = MusicCueLeave.Bar;

    /// <summary>Where it is entered when the music changes to it.</summary>
    public MusicCueEnter Enter { get; set; } = MusicCueEnter.Start;

    /// <summary>Whether an ask for a tag asks for this cue: the tag is its name or under it, as the game's music picks cues.</summary>
    public bool IsAskedBy(Tag asked) => asked.MatchesTag(new Tag(Name)) || Triggers.Any(trigger => asked.MatchesTag(trigger));
}
