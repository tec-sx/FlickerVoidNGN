using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Hub;

/// <summary>The small capitals and buttons of the ITEMS page.</summary>
public sealed class ItemsLabels
{
    public ItemsLabels(TextManager texts)
    {
        Weight = texts.Get(in InterfaceTexts.Weight);
        Money = texts.Get(in InterfaceTexts.Money);
        ItemWeight = texts.Get(in InterfaceTexts.ItemWeight);
        Worth = texts.Get(in InterfaceTexts.Worth);
        Does = texts.Get(in InterfaceTexts.Does);
        Chosen = texts.Get(in InterfaceTexts.Chosen);
        Drop = texts.Get(in InterfaceTexts.Drop);
    }

    public string Weight { get; }

    public string Money { get; }

    public string ItemWeight { get; }

    public string Worth { get; }

    public string Does { get; }

    public string Chosen { get; }

    public string Drop { get; }
}
