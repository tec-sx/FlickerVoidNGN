namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>
/// One corner of an opening: how far it reaches along the wall (<see cref="Across"/>) and up or down it (<see cref="Up"/>), each in
/// halves of the opening's smaller side (1 is the most a round corner can take), its outline and, for a pointed one, how pointed
/// (0 round, 1 the classic arch, more a lancet). A corner of size 0 is square.
/// </summary>
public struct OpeningCorner
{
    public float Across;
    public float Up;
    public CornerProfileType Profile;
    public float Amount;

    public OpeningCorner(float across, float up, CornerProfileType profile, float amount)
    {
        Across = across;
        Up = up;
        Profile = profile;
        Amount = amount;
    }

    /// <summary>A round corner of the size, as a plain number in the plan writes it.</summary>
    public static OpeningCorner Round(float size)
    {
        return new OpeningCorner(size, size, CornerProfileType.Round, 0);
    }

    public bool IsSquare
    {
        get
        {
            return Across <= 0 || Up <= 0;
        }
    }

    /// <summary>Whether the plan writes it as a plain number.</summary>
    public bool IsPlain
    {
        get
        {
            return Profile == CornerProfileType.Round && Across == Up;
        }
    }
}
