namespace Straylight.Editor.Acts;

/// <summary>The part of an act a clip or an event is of, and when it was there: moved since, it is of the part in whose band it lies.</summary>
internal readonly struct ActLaneItem
{
    public readonly int Part;

    public readonly float Time;

    public ActLaneItem(int part, float time)
    {
        Part = part;
        Time = time;
    }
}
