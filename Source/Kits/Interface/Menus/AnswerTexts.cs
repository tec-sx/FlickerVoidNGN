namespace Straylight.Kits.Interface.Menus;

/// <summary>The words of a question's two answers.</summary>
public sealed class AnswerTexts
{
    public AnswerTexts(string yes, string no)
    {
        Yes = yes;
        No = no;
    }

    public string Yes { get; }

    public string No { get; }
}
