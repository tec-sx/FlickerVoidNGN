namespace Straylight.Kits.Attributes;

/// <summary>Which of the kit's conditions or effects a rule is.</summary>
public enum AttributeRuleType : byte
{
    Attribute,
    HasModifier,
    CanTake,
    Check,
    CheckIs,
    ChangeAttribute,
    SetAttribute,
    ApplyModifier,
    RemoveModifier,
    RollCheck,
    ForgetCheck,
    TellPerson,
}
