using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace FlickerVoid.EditorLegacy.Controls;

/// <summary>A text block's text with the names it mentions in **bold**, as the designs' hints write them.</summary>
public static class MarkedText
{
    public static readonly AttachedProperty<string?> TextProperty =
        AvaloniaProperty.RegisterAttached<TextBlock, string?>("Text", typeof(MarkedText));

    private const string Mark = "**";

    static MarkedText()
    {
        TextProperty.Changed.AddClassHandler<TextBlock>(Show);
    }

    public static string? GetText(TextBlock block) => block.GetValue(TextProperty);

    public static void SetText(TextBlock block, string? value) => block.SetValue(TextProperty, value);

    public static IReadOnlyList<MarkedPart> Split(string text)
    {
        List<MarkedPart> parts = [];
        int at = 0;
        while (at < text.Length)
        {
            int open = text.IndexOf(Mark, at, StringComparison.Ordinal);
            int close = open < 0 ? -1 : text.IndexOf(Mark, open + Mark.Length, StringComparison.Ordinal);
            if (close < 0)
            {
                parts.Add(new MarkedPart(text[at..], false));
                break;
            }

            if (open > at)
            {
                parts.Add(new MarkedPart(text[at..open], false));
            }

            parts.Add(new MarkedPart(text[(open + Mark.Length)..close], true));
            at = close + Mark.Length;
        }

        return parts;
    }

    private static void Show(TextBlock block, AvaloniaPropertyChangedEventArgs args)
    {
        InlineCollection inlines = [];
        string text = args.NewValue as string ?? string.Empty;
        foreach (MarkedPart part in Split(text))
        {
            Run run = new(part.Text);
            if (part.IsBold)
            {
                run.FontWeight = FontWeight.SemiBold;
                run.Foreground = block.FindResource("EditorTextBrush") as IBrush;
            }

            inlines.Add(run);
        }

        block.Inlines = inlines;
    }
}
