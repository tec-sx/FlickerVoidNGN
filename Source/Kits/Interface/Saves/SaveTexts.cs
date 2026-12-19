using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Saves;

/// <summary>The SAVES page's words, as the old game had them. Texts with {0} are formats, filled in order.</summary>
public static class SaveTexts
{
    public static readonly LocalizedText SavesPage = new LocalizedText("Interface.Page.Saves", "SAVES", "The main menu's page of saves.");
    public static readonly LocalizedText LoadSection = new LocalizedText("Interface.Saves.LoadSection", "LOAD", "The saves page's section of saves to load.");
    public static readonly LocalizedText SaveSection = new LocalizedText("Interface.Saves.SaveSection", "SAVE", "The saves page's section of slots to save in.");
    public static readonly LocalizedText Load = new LocalizedText("Interface.Saves.Load", "LOAD", "A button: load the save chosen; in capitals.");
    public static readonly LocalizedText Save = new LocalizedText("Interface.Saves.Save", "SAVE", "A button: save in the slot chosen; in capitals.");
    public static readonly LocalizedText Delete = new LocalizedText("Interface.Saves.Delete", "DELETE", "A button: delete the save chosen; in capitals.");
    public static readonly LocalizedText Keep = new LocalizedText("Interface.Saves.Keep", "Keep", "The answer that keeps a save as it is.");
    public static readonly LocalizedText Stay = new LocalizedText("Interface.Saves.Stay", "Stay", "The answer that stays in the game.");
    public static readonly LocalizedText Quick = new LocalizedText("Interface.Saves.Quick", "QUICK", "The chip of a quick save; in capitals.");
    public static readonly LocalizedText Automatic = new LocalizedText("Interface.Saves.Automatic", "AUTO", "The chip of an automatic save; in capitals.");
    public static readonly LocalizedText Numbered = new LocalizedText("Interface.Saves.Numbered", "SLOT {0}", "The chip of a slot saved in by hand, {0} its number in two digits; in capitals.");
    public static readonly LocalizedText Empty = new LocalizedText("Interface.Saves.Empty", "EMPTY", "The title of a slot nothing is saved in; in capitals.");
    public static readonly LocalizedText EmptyLine = new LocalizedText("Interface.Saves.EmptyLine", "Nothing saved here yet.", "Under an empty slot's title.");
    public static readonly LocalizedText Untitled = new LocalizedText("Interface.Saves.Untitled", "A GAME", "The title of a save that tells nothing of what it is about; in capitals.");
    public static readonly LocalizedText Played = new LocalizedText("Interface.Saves.Played", "PLAYED", "On a save's card, before its time played; in capitals.");
    public static readonly LocalizedText Minutes = new LocalizedText("Interface.Saves.Minutes", "{0} min", "A time played under an hour: {0} minutes.");
    public static readonly LocalizedText HoursMinutes = new LocalizedText("Interface.Saves.HoursMinutes", "{0} h {1} min", "A time played: {0} hours and {1} minutes.");
    public static readonly LocalizedText Today = new LocalizedText("Interface.Saves.Today", "Today, {0}", "When a save was written today: {0} is the time.");
    public static readonly LocalizedText Yesterday = new LocalizedText("Interface.Saves.Yesterday", "Yesterday, {0}", "When a save was written yesterday: {0} is the time.");
    public static readonly LocalizedText NothingSaved = new LocalizedText("Interface.Saves.NothingSaved", "Nothing is saved yet.", "Under LOAD when there are no saves.");
    public static readonly LocalizedText Blocked = new LocalizedText("Interface.Saves.Blocked", "The game can't be saved right now.", "Under SAVE while saving is held off.");
    public static readonly LocalizedText DeleteAsk = new LocalizedText("Interface.Saves.DeleteAsk", "Delete this save?", "Asked before deleting a save.");
    public static readonly LocalizedText DeleteLine = new LocalizedText("Interface.Saves.DeleteLine", "{0}, {1}, is gone for good.", "Under the question before deleting: {0} the save's chip, {1} its title.");
    public static readonly LocalizedText OverwriteAsk = new LocalizedText("Interface.Saves.OverwriteAsk", "Save over this save?", "Asked before saving over a save.");
    public static readonly LocalizedText OverwriteLine = new LocalizedText("Interface.Saves.OverwriteLine", "{0}, {1}, from {2}, is replaced.", "Under the question before saving over: {0} the chip, {1} the title, {2} when it was written.");
    public static readonly LocalizedText LoadAsk = new LocalizedText("Interface.Saves.LoadAsk", "Load this save?", "Asked before loading in a game.");
    public static readonly LocalizedText LoadLine = new LocalizedText("Interface.Saves.LoadLine", "What is not saved of this game is lost.", "Under the question before loading in a game.");
}
