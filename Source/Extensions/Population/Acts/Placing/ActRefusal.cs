using Straylight.Extensions.Acts.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Acts.Placing;

/// <summary>Why an act does not start: what is wrong, in which version, and with whom.</summary>
public struct ActRefusal
{
    public ActRefusalType Type;

    /// <summary>The version it is about, -1 for the act as a whole.</summary>
    public int Version;

    /// <summary>The role it is about.</summary>
    public int Role;

    public Entity Who;

    public static ActRefusal Of(ActRefusalType type, int role, Entity who)
    {
        ActRefusal refusal = new ActRefusal();
        refusal.Type = type;
        refusal.Version = -1;
        refusal.Role = role;
        refusal.Who = who;
        return refusal;
    }

    /// <summary>The reason as the player reads it: <c>No room here</c>.</summary>
    public LocalizedText GetText()
    {
        switch (Type)
        {
            case ActRefusalType.Engaged:
                return ActTexts.Busy;
            case ActRefusalType.InUse:
                return ActTexts.InUse;
            case ActRefusalType.TooHeavy:
                return ActTexts.TooHeavy;
            case ActRefusalType.TooFar:
                return ActTexts.TooFar;
            case ActRefusalType.WrongSide:
                return ActTexts.WrongSide;
            case ActRefusalType.WrongHeight:
                return ActTexts.WrongHeight;
            case ActRefusalType.NothingBehind:
            case ActRefusalType.NothingBeside:
                return ActTexts.WrongPlace;
            case ActRefusalType.NoGround:
            case ActRefusalType.Uneven:
                return ActTexts.NoGround;
            case ActRefusalType.NoRoom:
            case ActRefusalType.InTheWay:
            case ActRefusalType.Taken:
                return ActTexts.NoRoom;
            case ActRefusalType.Missing:
                return ActTexts.Nobody;
            default:
                return ActTexts.NotNow;
        }
    }

    /// <summary>The reason as a designer reads it: <c>Standing: no room for Bram.</c> Makes text, so it is not for every frame.</summary>
    public string Describe(ActFile? file, EntityNames names)
    {
        string role = string.Empty;
        string version = string.Empty;
        if (file is not null)
        {
            role = file.Roles[Role].Name;
            if (Version >= 0)
            {
                version = file.Versions[Version].Name + ": ";
            }
        }

        string who = names.GetName(Who);
        if (who.Length == 0)
        {
            who = role;
        }

        return version + Say(role, who);
    }

    private string Say(string role, string who)
    {
        switch (Type)
        {
            case ActRefusalType.None:
                return "it can start.";
            case ActRefusalType.Unknown:
                return "there is no such act.";
            case ActRefusalType.TooMany:
                return "too many acts play already.";
            case ActRefusalType.Missing:
                return "nobody is there for " + role + ".";
            case ActRefusalType.Engaged:
                return who + " is in an act already.";
            case ActRefusalType.NotAccepted:
                return who + " is not what " + role + " takes.";
            case ActRefusalType.InUse:
                return who + " is in somebody's hands, sat on or broken.";
            case ActRefusalType.TooHeavy:
                return who + " is too heavy for those who are there.";
            case ActRefusalType.Condition:
                return who + " is not as " + role + " has to be.";
            case ActRefusalType.TooFar:
                return who + " is too far away.";
            case ActRefusalType.WrongSide:
                return who + " stands on the wrong side.";
            case ActRefusalType.WrongHeight:
                return who + " is too tall or too short.";
            case ActRefusalType.NothingBehind:
                return "nothing to lean on behind " + who + ".";
            case ActRefusalType.NothingBeside:
                return "what it needs is not beside it.";
            case ActRefusalType.NoGround:
                return "no ground to stand on for " + who + ".";
            case ActRefusalType.Uneven:
                return "the ground is too uneven for " + who + ".";
            case ActRefusalType.NoRoom:
                return "no room for " + who + ".";
            case ActRefusalType.InTheWay:
                return "something is in the way of " + who + ".";
            case ActRefusalType.Taken:
                return "another act has the place of " + who + ".";
            case ActRefusalType.NoWay:
                return who + " cannot get there.";
            default:
                return who + " walked away.";
        }
    }
}
