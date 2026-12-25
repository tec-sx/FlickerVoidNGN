namespace Straylight.Kits.Interface.Pages;

/// <summary>How a line of a sheet page, or a row of its card, stands: a plain number, what the player has, what can be taken now, what can't, and what lacks.</summary>
public enum SheetStandType
{
    Plain,
    Own,
    Open,
    Shut,
    Short,
}
