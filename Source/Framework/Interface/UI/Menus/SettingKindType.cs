namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>How a settings row shows its variable: a switch, one of a few choices, or an amount on a slider.</summary>
public enum SettingKindType : byte
{
    Switch,
    Choice,
    Amount,
}
