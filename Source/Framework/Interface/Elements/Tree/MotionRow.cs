namespace Straylight.Framework.Elements.Tree;

/// <summary>An element on its way from one look to another: where it began, what shows now and where it goes, as rows of the styles.</summary>
internal struct MotionRow
{
    public int Node;
    public int From;
    public int Shown;
    public int To;

    /// <summary>How long it has been, how much of that it only waits, and how long it takes after that.</summary>
    public float Time;
    public float Wait;
    public float Seconds;
    public bool IsEven;

    /// <summary>What changes on the way: what the layout, the texts and the shapes read; only its place when none of them.</summary>
    public bool MovesLayout;
    public bool MovesLook;
    public bool MovesColor;
}
