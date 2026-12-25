using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface;

/// <summary>Every word the courtyard's pages and HUD parts show of their own.</summary>
public static class CourtyardTexts
{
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
    public static readonly LocalizedText Tracked = new LocalizedText("Interface.Hud.Tracked", "TRACKED", "Over the waypoint at the HUD's top right.");
    public static readonly LocalizedText Quests = new LocalizedText("Interface.Journal.Quests", "QUESTS", "Over the quests on the map page.");
    public static readonly LocalizedText Active = new LocalizedText("Interface.Journal.Active", "GOING ON", "A quest that goes on.");
    public static readonly LocalizedText Completed = new LocalizedText("Interface.Journal.Completed", "DONE", "A quest completed.");
    public static readonly LocalizedText Failed = new LocalizedText("Interface.Journal.Failed", "FAILED", "A quest failed.");
    public static readonly LocalizedText BoardTitle = new LocalizedText("World.Board.Title", "The Yard", "On top of the board in the yard.");
    public static readonly LocalizedText BoardRings = new LocalizedText("World.Board.Rings", "THE BELL RANG", "Over how often it did, on the board in the yard.");
    public static readonly LocalizedText BoardLantern = new LocalizedText("World.Board.Lantern", "LANTERN", "On the switch of the lantern, on the board in the yard.");
    public static readonly LocalizedText Continue = new LocalizedText("Interface.Talk.Continue", "Continue", "The key hint that goes on from a line.");
    public static readonly LocalizedText Leave = new LocalizedText("Interface.Talk.Leave", "Leave", "The key hint that leaves a conversation.");

    public static readonly LocalizedText Perks = new LocalizedText("Interface.Sheet.Perks", "PERKS", "Over the perks.");
    public static readonly LocalizedText Abilities = new LocalizedText("Interface.Sheet.Abilities", "ABILITIES", "Over the abilities.");
    public static readonly LocalizedText Known = new LocalizedText("Interface.Sheet.Known", "KNOWN", "A perk the player has.");
    public static readonly LocalizedText CanLearn = new LocalizedText("Interface.Sheet.CanLearn", "CAN LEARN", "A perk that can be learned now.");
    public static readonly LocalizedText NotYet = new LocalizedText("Interface.Sheet.NotYet", "NOT YET", "A perk that can't be learned yet.");
    public static readonly LocalizedText NotKnown = new LocalizedText("Interface.Sheet.NotKnown", "NOT KNOWN", "An ability nothing grants.");
    public static readonly LocalizedText Ready = new LocalizedText("Interface.Sheet.Ready", "READY", "An ability that can be used now.");
    public static readonly LocalizedText NotNow = new LocalizedText("Interface.Sheet.NotNow", "NOT NOW", "An ability the player has and can't use now.");
    public static readonly LocalizedText Learn = new LocalizedText("Interface.Sheet.Learn", "Learn", "Takes the perk.");
    public static readonly LocalizedText Needs = new LocalizedText("Interface.Sheet.Needs", "Needs:", "Before what a perk or an ability lacks.");
    public static readonly LocalizedText Met = new LocalizedText("Interface.Sheet.Met", "DONE", "Beside a condition that holds.");
    public static readonly LocalizedText Perk = new LocalizedText("Interface.Sheet.Perk", "PERK", "Beside a perk's name.");
    public static readonly LocalizedText Item = new LocalizedText("Interface.Sheet.Item", "ITEM", "Beside what an item gives while it is worn.");
    public static readonly LocalizedText State = new LocalizedText("Interface.Sheet.State", "STATE", "Beside a state that passes.");
    public static readonly LocalizedText By = new LocalizedText("Interface.Sheet.By", "BY", "Before the ability that brings a state.");
    public static readonly LocalizedText Check = new LocalizedText("Interface.Sheet.Check", "CHECK", "Beside something rolled for.");
    public static readonly LocalizedText Ability = new LocalizedText("Interface.Sheet.Ability", "ABILITY", "Beside an ability's name.");
    public static readonly LocalizedText OutOf = new LocalizedText("Interface.Sheet.OutOf", "OF", "Between a number and the most it goes to.");
    public static readonly LocalizedText ComesFrom = new LocalizedText("Interface.Sheet.ComesFrom", "WHERE IT COMES FROM", "Over what makes up a number, or what gives an ability.");
    public static readonly LocalizedText UsedFor = new LocalizedText("Interface.Sheet.UsedFor", "WHAT ASKS FOR IT", "Over what reads a number.");
    public static readonly LocalizedText UsedForNothing = new LocalizedText("Interface.Sheet.UsedForNothing", "Nothing you know of yet", "Where nothing reads a number.");
    public static readonly LocalizedText Changes = new LocalizedText("Interface.Sheet.Changes", "WHAT CHANGES", "Over each number before and after.");
    public static readonly LocalizedText ChangesNothing = new LocalizedText("Interface.Sheet.ChangesNothing", "Nothing more now", "Where nothing would change.");
    public static readonly LocalizedText Gives = new LocalizedText("Interface.Sheet.Gives", "WHAT IT GIVES", "Over what a perk gives its owner.");
    public static readonly LocalizedText WayTo = new LocalizedText("Interface.Sheet.WayTo", "THE WAY TO IT", "Over what a perk asks for.");
    public static readonly LocalizedText Lasts = new LocalizedText("Interface.Sheet.Lasts", "Lasts", "Before how many hours it lasts.");
    public static readonly LocalizedText Hours = new LocalizedText("Interface.Sheet.Hours", "h", "After a count of hours.");
    public static readonly LocalizedText Asleep = new LocalizedText("Interface.Sheet.Asleep", "NOT NOW", "A part of a number that does not count now.");
    public static readonly LocalizedText Outdone = new LocalizedText("Interface.Sheet.Outdone", "OUTDONE", "A part of a number another of its group outdoes.");
    public static readonly LocalizedText Overridden = new LocalizedText("Interface.Sheet.Overridden", "REPLACED", "A part of a number something else sets outright.");

    // The words the views name by their keys.
    private static readonly LocalizedText[] Named = new LocalizedText[]
    {
        Weight, Money, Chosen, ItemWeight, Worth, Does, Drop, Use, NoMap, Place, Tracked, Away, Track, North, Quests,
        BoardTitle, BoardRings, BoardLantern,
    };

    public static void Declare(TextManager texts)
    {
        for (int i = 0; i < Named.Length; i++)
        {
            texts.Declare(in Named[i]);
        }
    }
}
