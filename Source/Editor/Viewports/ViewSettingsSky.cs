using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

using Straylight.Editor.Controls;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Viewports;
using M = Straylight.Framework.Presentation.Direction.Moods.MoodValues;

namespace Straylight.Editor.Viewports;

/// <summary>An illustrative sky palette drawn directly from the View tab's fields, not a second scene renderer.</summary>
public sealed class ViewSettingsSky : Control
{
    private const double SceneWidth = 420;
    private const double SceneHeight = 90;
    private static readonly Geometry Ridge = StreamGeometry.Parse("M0 46 21 48 39 42 69 55 96 52 113 58 157 57 190 64 224 61 237 57 260 59 296 48 310 50 342 39 351 45 375 43 420 54V90H0Z");
    private static readonly Geometry Hills = StreamGeometry.Parse("M0 54 24 57 49 51 82 63 102 60 137 67 182 65 196 70 237 66 267 60 299 62 324 54 340 53 363 51 386 43 420 38V90H0Z");
    private static readonly Geometry Ground = StreamGeometry.Parse("M0 47 21 51 47 64 75 65 118 79 198 82 235 79 275 75 337 64 351 67 383 55 420 53V90H0Z");
    private static readonly Geometry Valley = StreamGeometry.Parse("M0 54Q200 112 420 54V90H0Z");
    private static readonly Geometry Crescent = StreamGeometry.Parse("M0-6A6 6 0 1 0 6 2A7 7 0 0 1 0-6Z");
    private static readonly Geometry Pines = MakePines();
    private ViewSettingsViewModel? _settings;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_settings is not null)
        {
            _settings.Edited -= InvalidateVisual;
        }

        _settings = DataContext as ViewSettingsViewModel;
        if (_settings is not null)
        {
            _settings.Edited += InvalidateVisual;
        }

        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = Math.Min(availableSize.Width, SceneWidth);
        return new Size(width, width * SceneHeight / SceneWidth);
    }

    public override void Render(DrawingContext context)
    {
        if (_settings is null)
        {
            return;
        }

        Matrix scale = Matrix.CreateScale(Bounds.Width / SceneWidth, Bounds.Height / SceneHeight);
        using DrawingContext.PushedState transformed = context.PushTransform(scale);
        Rect bounds = new Rect(0, 0, SceneWidth, SceneHeight);
        using DrawingContext.PushedState clipped = context.PushClip(bounds);

        Color zenith = Swatch(M.SkyZenith);
        Color horizon = Swatch(M.SkyHorizon);
        Color ground = Swatch(M.SkyGround);
        double transition = 0.77 - Number(M.HorizonSoftness) * 0.3;
        LinearGradientBrush air = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(zenith, 0), new GradientStop(horizon, transition), new GradientStop(ground, 1) }
        };
        context.DrawRectangle(air, null, bounds);
        DrawLights(context);

        IBrush ink = ThemeColors.Brush(this, "EditorDeepBrush");
        using (context.PushOpacity(0.45))
        {
            context.DrawGeometry(ink, null, Ridge);
        }

        using (context.PushOpacity(0.7))
        {
            context.DrawGeometry(ink, null, Hills);
        }

        SolidColorBrush floor = new SolidColorBrush(ground);
        context.DrawGeometry(floor, null, Ground);
        using (context.PushOpacity(0.85))
        {
            context.DrawGeometry(ink, null, Pines);
        }

        context.DrawGeometry(ink, null, Valley);
    }

    private void DrawLights(DrawingContext context)
    {
        IBrush star = ThemeColors.Brush(this, "EditorTextBrush");
        double stars = Number(M.StarIntensity) * 0.65;
        using (context.PushOpacity(Math.Clamp(stars, 0, 1)))
        {
            for (int index = 0; index < 34; index++)
            {
                Point position = new Point((index * 71 + 15) % 420, (index * index * 11 + index * 3 + 7) % 39);
                double size = 0.35 + index % 5 * 0.1;
                context.DrawEllipse(star, null, position, size, size);
            }
        }

        Point sun = Position(M.SunDirection);
        Color light = Swatch(M.SunColor);
        double intensity = Number(M.SunIntensity) * Number(M.SunDiscIntensity) / 8;
        using (context.PushOpacity(Math.Clamp(intensity, 0, 1)))
        {
            double glow = Number(M.SunGlow) * 1.5;
            Color center = ThemeColors.Fade(light, glow);
            Color edge = ThemeColors.Fade(light, 0);
            RadialGradientBrush bloom = new RadialGradientBrush
            {
                GradientStops = { new GradientStop(center, 0), new GradientStop(edge, 1) }
            };
            double radius = Number(M.SunGlowSize) * 2.56;
            context.DrawEllipse(bloom, null, sun, radius, radius);
            double disc = Number(M.SunDiscSize) * 3.5;
            disc = Math.Min(24, disc);
            SolidColorBrush brush = new SolidColorBrush(light);
            context.DrawEllipse(brush, null, sun, disc, disc);
        }

        Point moon = Position(M.MoonDirection);
        Color tint = Swatch(M.MoonColor);
        double brightness = Number(M.MoonIntensity) * Number(M.MoonDiscIntensity) * 1.5;
        Color faded = ThemeColors.Fade(tint, brightness);
        SolidColorBrush crescent = new SolidColorBrush(faded);
        double scale = Number(M.MoonDiscSize) / 2.5;
        Matrix atMoon = Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(moon.X, moon.Y);
        using DrawingContext.PushedState translated = context.PushTransform(atMoon);
        context.DrawGeometry(crescent, null, Crescent);
    }

    private Point Position(int index)
    {
        VectorFieldViewModel direction = (VectorFieldViewModel)_settings!.Fields[index];
        double x = Math.Clamp(direction.X, -1, 1);
        double y = Math.Clamp(direction.Y, -1, 1);
        return new Point(210 + x * 155, 36 - y * 20);
    }

    private Color Swatch(int index)
    {
        ColorFieldViewModel field = (ColorFieldViewModel)_settings!.Fields[index];
        System.Numerics.Vector3 srgb = field.Color;
        byte red = (byte)MathF.Round(srgb.X * 255);
        byte green = (byte)MathF.Round(srgb.Y * 255);
        byte blue = (byte)MathF.Round(srgb.Z * 255);
        return Color.FromRgb(red, green, blue);
    }

    private double Number(int index)
    {
        NumberFieldViewModel field = (NumberFieldViewModel)_settings!.Fields[index];
        return field.Value;
    }

    private static Geometry MakePines()
    {
        StreamGeometry trees = new StreamGeometry();
        using StreamGeometryContext path = trees.Open();
        path.SetFillRule(FillRule.NonZero);
        for (int index = 0; index < 73; index++)
        {
            double x = index * 6 - 6;
            double y = 82 - 32 * Math.Abs(x - 207) / 210;
            double height = 4 + index * index * 17 % 13;
            Point tip = new Point(x, y - height);
            Point left = new Point(x - 6, y + height * 0.3);
            Point right = new Point(x + 6, y + height * 0.3);
            path.BeginFigure(tip, true);
            path.LineTo(left);
            path.LineTo(right);
            path.EndFigure(true);
        }

        return trees;
    }
}
