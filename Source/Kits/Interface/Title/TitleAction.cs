using Straylight.Framework.Interface.UI;

namespace Straylight.Kits.Interface.Title;

/// <summary>One of the big choices of the GAME page: its number, its name, the line under it and what it does.</summary>
public sealed class TitleAction
{
    public TitleAction(string number, string title, string line, UICommand take)
    {
        Number = number;
        Title = title;
        Line = line;
        TakeCommand = take;
    }

    public string Number { get; }

    public string Title { get; }

    public string Line { get; }

    public UICommand TakeCommand { get; }

    public bool IsEnabled
    {
        get
        {
            return TakeCommand.IsEnabled;
        }
    }
}
