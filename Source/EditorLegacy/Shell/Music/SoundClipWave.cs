using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using FlickerVoid.EditorLegacy.Controls.Mix;
using FlickerVoid.EditorLegacy.Core.Music;

namespace FlickerVoid.EditorLegacy.Music;

/// <summary>The selected clip's waveform with the cue's beats and bars drawn over it, so a loop that is off the grid shows it.</summary>
public sealed class SoundClipWave : Control
{
    public static readonly StyledProperty<MusicEditorViewModel?> EditorProperty =
        AvaloniaProperty.Register<SoundClipWave, MusicEditorViewModel?>(nameof(Editor));

    static SoundClipWave()
    {
        AffectsRender<SoundClipWave>(EditorProperty);
    }

    public MusicEditorViewModel? Editor
    {
        get => GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        IBrush deep = DecibelScale.Brush(this, "EditorDeepBrush", Brushes.Black);
        context.DrawRectangle(deep, null, new Rect(Bounds.Size), 3, 3);
        if (Editor is not { SelectedClip: { } selected } editor || editor.SelectedInfo is not { } info)
        {
            return;
        }

        double mid = Bounds.Height / 2;
        IBrush wave = DecibelScale.Brush(this, "EditorAccentBrush", Brushes.Orange);
        Pen pen = new(wave, 1);
        for (int column = 0; column < (int)Bounds.Width; column += 2)
        {
            int peak = Math.Min(info.Peaks.Length - 1, (int)(column / Bounds.Width * info.Peaks.Length));
            double amount = info.Peaks[peak] * (mid - 4);
            context.DrawLine(pen, new Point(column, mid - amount), new Point(column, mid + amount));
        }

        double tempo = 120;
        if (selected.Layer.Tempo > 0)
        {
            tempo = selected.Layer.Tempo;
        }
        else if (editor.Tempo > 0)
        {
            tempo = (double)editor.Tempo;
        }

        double beatSeconds = 60 / tempo;
        int perBar = (int)editor.BeatsPerBar;
        IBrush line = DecibelScale.Brush(this, "EditorLineBrush", Brushes.Gray);
        IBrush strong = DecibelScale.Brush(this, "EditorMutedTextBrush", Brushes.LightGray);
        int beat = 0;
        for (double at = 0; at < info.Seconds; at += beatSeconds, beat++)
        {
            double x = at / info.Seconds * Bounds.Width;
            bool bar = beat % perBar == 0;
            if (bar)
            {
                context.DrawLine(new Pen(strong, 1), new Point(x, 0), new Point(x, Bounds.Height));
            }
            else
            {
                context.DrawLine(new Pen(line, 1), new Point(x, mid - 10), new Point(x, mid + 10));
            }
        }
    }
}
