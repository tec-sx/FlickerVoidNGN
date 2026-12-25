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
    public static readonly LocalizedText Section = new LocalizedText("Interface.Menu.Section", "Section", "The key hint that chooses a section of the page.");
    public static readonly LocalizedText Hub = new LocalizedText("Interface.Hud.Hub", "Hub", "The HUD's key hint that opens the hub.");

    public static readonly LocalizedText GamePage = new LocalizedText("Interface.Page.Game", "GAME", "The page of the big choices.");
    public static readonly LocalizedText TitleRoot = new LocalizedText("Interface.Title", "Title", "The title's menu.");
    public static readonly LocalizedText PauseRoot = new LocalizedText("Interface.PauseMenu", "Pause", "The pause menu.");
    public static readonly LocalizedText Continue = new LocalizedText("Interface.Game.Continue", "Continue", "Loads the newest save.");
    public static readonly LocalizedText ContinueLine = new LocalizedText("Interface.Game.ContinueLine", "From the last save", "Under Continue.");
    public static readonly LocalizedText MainMenu = new LocalizedText("Interface.Game.MainMenu", "Main menu", "Leaves the game for the title.");
    public static readonly LocalizedText MainMenuLine = new LocalizedText("Interface.Game.MainMenuLine", "Back to the title", "Under Main menu.");
    public static readonly LocalizedText MainMenuAsk = new LocalizedText("Interface.Game.MainMenuAsk", "Leave for the main menu?", "Asked before leaving the game for the title.");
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
    public static readonly LocalizedText SpeedLights = new LocalizedText("Interface.Speed.Lights", "LIGHTS", "On the speedometer, lit while the lamps are.");
    public static readonly LocalizedText SpeedReverse = new LocalizedText("Interface.Speed.Reverse", "REVERSE", "On the speedometer, lit in reverse.");
    public static readonly LocalizedText SpeedBrake = new LocalizedText("Interface.Speed.Brake", "BRAKE", "On the speedometer, lit while the hand brake is on.");
    public static readonly LocalizedText SpeedCondition = new LocalizedText("Interface.Speed.Condition", "CONDITION", "Beside the bar of how sound the vehicle is.");
    public static readonly LocalizedText SpeedStalled = new LocalizedText("Interface.Speed.Stalled", "ENGINE STALLED", "On the speedometer while the engine has stalled.");
    public static readonly LocalizedText Played = new LocalizedText("Interface.Game.Played", "PLAYED", "The card's row of the time played.");
}
