using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Controls;

/// <summary>A number on its way to another, as evenly or as gently as an element's style says its changes are.</summary>
internal struct Glide
{
    public float From;
    public float To;
    public float Now;
    public float Time;
    public float Seconds;
    public bool IsEven;

    public readonly bool IsMoving
    {
        get
        {
            return Seconds > 0;
        }
    }

    /// <summary>Is at a number at once.</summary>
    public void Set(float to)
    {
        this = default;
        From = to;
        To = to;
        Now = to;
    }

    /// <summary>Goes to a number from where it is now, in the time the style says.</summary>
    public void Begin(float to, in LookStyle style)
    {
        if (style.TransitionSeconds <= 0)
        {
            Set(to);
            return;
        }

        From = Now;
        To = to;
        Time = 0;
        Seconds = style.TransitionSeconds;
        IsEven = style.IsEven;
    }

    public void Advance(float seconds)
    {
        Time += seconds;
        if (Time >= Seconds)
        {
            Set(To);
            return;
        }

        float left = 1 - (Time / Seconds);
        if (!IsEven)
        {
            left = left * left * left;
        }

        Now = To + ((From - To) * left);
    }
}
