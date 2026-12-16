using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>The small capitals and buttons of the ITEMS page.</summary>
public sealed class ItemsLabels
{
    public ItemsLabels(TextManager texts)
    {
        Weight = texts.Get(in CourtyardTexts.Weight);
        Money = texts.Get(in CourtyardTexts.Money);
        ItemWeight = texts.Get(in CourtyardTexts.ItemWeight);
        Worth = texts.Get(in CourtyardTexts.Worth);
        Does = texts.Get(in CourtyardTexts.Does);
        Chosen = texts.Get(in CourtyardTexts.Chosen);
        Drop = texts.Get(in CourtyardTexts.Drop);
    }

    public string Weight { get; }

    public string Money { get; }

    public string ItemWeight { get; }

    public string Worth { get; }

    public string Does { get; }

    public string Chosen { get; }

    public string Drop { get; }
}
