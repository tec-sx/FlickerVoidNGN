namespace Straylight.Kits.Interface.Pages;

/// <summary>The game's side of a sheet page: it lays the lines from its own kits, as this kit knows none.</summary>
public abstract class SheetSource
{
    /// <summary>Called as the page shows and after each act: adds the page's lines (<see cref="SheetContent.Add"/>).</summary>
    public abstract void Fill(SheetContent page);

    /// <summary>The line's button was pressed.</summary>
    public virtual void Act(SheetLine line)
    {
    }
}
