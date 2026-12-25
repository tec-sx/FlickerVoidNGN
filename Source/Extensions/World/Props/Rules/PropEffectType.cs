namespace Straylight.Extensions.Props.Rules;

/// <summary>What an effect does to a prop.</summary>
public enum PropEffectType : byte
{
    OpenPart,
    Switch,
    Break,
    Mend,
    Loosen,
    Ignite,
    Extinguish,
    Dry,
    SetLook,
    ClearPieces,
    Push,
}
