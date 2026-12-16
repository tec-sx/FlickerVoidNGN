using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface;

/// <summary>Every word the kit's views show of their own, as localized texts named <c>Interface.*</c>.</summary>
public static class InterfaceTexts
{
    public static readonly LocalizedText Paused = new LocalizedText("Interface.Menu.Paused", "PAUSED", "At the left of the hub's bar.");
    public static readonly LocalizedText Yes = new LocalizedText("Interface.Menu.Yes", "Yes", "Answers a question yes.");
    public static readonly LocalizedText No = new LocalizedText("Interface.Menu.No", "No", "Answers a question no.");
    public static readonly LocalizedText Back = new LocalizedText("Interface.Menu.Back", "Back", "The key hint that leaves a menu.");
    public static readonly LocalizedText Choose = new LocalizedText("Interface.Menu.Choose", "Choose", "The key hint that takes what is in focus.");
    public static readonly LocalizedText Pages = new LocalizedText("Interface.Menu.Pages", "Pages", "The key hint that turns the pages.");
    public static readonly LocalizedText Hub = new LocalizedText("Interface.Hud.Hub", "Hub", "The HUD's key hint that opens the hub.");

    public static readonly LocalizedText GamePage = new LocalizedText("Interface.Page.Game", "GAME", "The page of the big choices.");
    public static readonly LocalizedText ItemsPage = new LocalizedText("Interface.Page.Items", "ITEMS", "The page of what is carried.");
    public static readonly LocalizedText MapPage = new LocalizedText("Interface.Page.Map", "MAP", "The page of the map.");
    public static readonly LocalizedText TitleRoot = new LocalizedText("Interface.Title", "Title", "The title's menu.");
    public static readonly LocalizedText HubRoot = new LocalizedText("Interface.HubMenu", "Hub", "The hub's menu.");

    public static readonly LocalizedText Resume = new LocalizedText("Interface.Game.Resume", "Resume", "Closes the hub.");
    public static readonly LocalizedText ResumeLine = new LocalizedText("Interface.Game.ResumeLine", "Back to where you stood", "Under Resume.");
    public static readonly LocalizedText NewGame = new LocalizedText("Interface.Game.New", "New game", "Starts the game from its first scene.");
    public static readonly LocalizedText NewGameLine = new LocalizedText("Interface.Game.NewLine", "From the start", "Under New game.");
    public static readonly LocalizedText Quit = new LocalizedText("Interface.Game.Quit", "Quit", "Leaves the game.");
    public static readonly LocalizedText QuitLine = new LocalizedText("Interface.Game.QuitLine", "To the desktop", "Under Quit.");
    public static readonly LocalizedText QuitAsk = new LocalizedText("Interface.Game.QuitAsk", "Quit the game?", "Asked before quitting.");
    public static readonly LocalizedText QuitAskLine = new LocalizedText("Interface.Game.QuitAskLine", "What is not saved is lost.", "Under the quit question.");
    public static readonly LocalizedText Now = new LocalizedText("Interface.Game.Now", "NOW", "Over the card of what is going on.");
    public static readonly LocalizedText Time = new LocalizedText("Interface.Game.Time", "TIME", "The card's row of the day and hour.");
    public static readonly LocalizedText Tracked = new LocalizedText("Interface.Game.Tracked", "TRACKED", "The card's row of the waypoint.");
    public static readonly LocalizedText Played = new LocalizedText("Interface.Game.Played", "PLAYED", "The card's row of the time played.");

    public static readonly LocalizedText Weight = new LocalizedText("Interface.Items.Weight", "WEIGHT", "Over the carried weight.");
    public static readonly LocalizedText Money = new LocalizedText("Interface.Items.Money", "MONEY", "Over the money carried.");
    public static readonly LocalizedText ItemWeight = new LocalizedText("Interface.Items.ItemWeight", "WEIGHT", "The item card's weight row.");
    public static readonly LocalizedText Worth = new LocalizedText("Interface.Items.Worth", "WORTH", "The item card's worth row.");
    public static readonly LocalizedText Does = new LocalizedText("Interface.Items.Does", "DOES", "The item card's row of its use.");
    public static readonly LocalizedText Chosen = new LocalizedText("Interface.Items.Chosen", "CHOSEN", "Over the item card.");
    public static readonly LocalizedText Drop = new LocalizedText("Interface.Items.Drop", "Drop", "Puts the item down.");
    public static readonly LocalizedText Use = new LocalizedText("Interface.Items.Use", "Use", "Uses the item.");
    public static readonly LocalizedText Wear = new LocalizedText("Interface.Items.Wear", "Wear", "Puts the item on.");
    public static readonly LocalizedText TakeOff = new LocalizedText("Interface.Items.TakeOff", "Take off", "Takes the item off.");
    public static readonly LocalizedText UsedUp = new LocalizedText("Interface.Items.UsedUp", "Used up as it is used", "What a consumed item does.");

    public static readonly LocalizedText NoMap = new LocalizedText("Interface.Map.None", "No map of this place.", "Where no map covers the player.");
    public static readonly LocalizedText North = new LocalizedText("Interface.Map.North", "N", "The map's north.");
    public static readonly LocalizedText Quest = new LocalizedText("Interface.Map.Quest", "QUEST", "The marker card's quest row.");
    public static readonly LocalizedText Next = new LocalizedText("Interface.Map.Next", "NEXT", "The marker card's next step row.");
    public static readonly LocalizedText Away = new LocalizedText("Interface.Map.Away", "AWAY", "The marker card's distance row.");
    public static readonly LocalizedText Place = new LocalizedText("Interface.Map.Place", "PLACE", "The marker card's kind.");
    public static readonly LocalizedText SetWaypoint = new LocalizedText("Interface.Map.SetWaypoint", "Set waypoint", "Tracks the chosen marker.");
    public static readonly LocalizedText ClearWaypoint = new LocalizedText("Interface.Map.ClearWaypoint", "Clear waypoint", "Stops tracking.");
    public static readonly LocalizedText Track = new LocalizedText("Interface.Map.Track", "Track", "Tracks the chosen marker.");

    public static readonly LocalizedText East = new LocalizedText("Interface.Compass.East", "E", "The compass's east.");
    public static readonly LocalizedText South = new LocalizedText("Interface.Compass.South", "S", "The compass's south.");
    public static readonly LocalizedText West = new LocalizedText("Interface.Compass.West", "W", "The compass's west.");
}
