namespace Straylight.Kits.Interface.Pages;

/// <summary>How a line of a sheet page stands: a plain number, what the player has, what can be taken now, and what can't.</summary>
public enum SheetStandType
{
    Plain,
    Own,
    Open,
    Shut,
}
