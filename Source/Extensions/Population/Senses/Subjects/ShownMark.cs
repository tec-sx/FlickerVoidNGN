using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Subjects;

/// <summary>A mark shown for a time: who carries it, what it was done to, and the seconds left.</summary>
internal readonly struct ShownMark
{
    public readonly Entity Subject;
    public readonly Tag Mark;
    public readonly Entity About;
    public readonly float Left;

    public ShownMark(Entity subject, Tag mark, Entity about, float left)
    {
        Subject = subject;
        Mark = mark;
        About = about;
        Left = left;
    }
}
