using System.Numerics;
using System.Text.Json.Serialization.Metadata;

using Arch.Core;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Moods;
using FlickerVoid.EngineLegacy.Rendering.Serialization;
using FlickerVoid.EngineLegacy.Rendering.Sky;

namespace FlickerVoid.EditorLegacy.Viewports;

public sealed partial class ViewportViewModel
{
    private static readonly QueryDescription Environments = new QueryDescription().WithAll<SceneEnvironment>();

    private readonly Dictionary<string, object?> _looks = [];

    /// <summary>The hour of the day the viewport draws the scene's environment at; a scene opens at its start hour.</summary>
    [ObservableProperty]
    public partial float Hour { get; set; } = 12;

    /// <summary>The hour as a clock says it (18:30), for the viewport's time button.</summary>
    public string HourText
    {
        get
        {
            int minutes = (int)MathF.Round(Hour * MinutesInHour) % MinutesInDay;
            if (minutes < 0)
            {
                minutes += MinutesInDay;
            }

            return $"{minutes / MinutesInHour:00}:{minutes % MinutesInHour:00}";
        }
    }

    private const int MinutesInHour = 60;

    private const int MinutesInDay = 24 * MinutesInHour;

    partial void OnHourChanged(float value) => OnPropertyChanged(nameof(HourText));

    /// <summary>The environment file an editor has open, drawn in place of the scene's own; null draws the scene's.</summary>
    public string? EnvironmentPath { get; set; }

    /// <summary>The day the viewport draws the moon on: a full moon unless changed.</summary>
    public int Day { get; set; } = (int)MathF.Round(SunPath.MoonMonthDays / 2);

    /// <summary>The mood file the View tab edits, whose values the viewport lays over the environment and lens; null for none.</summary>
    public string? MoodPath { get; set; }

    /// <summary>The mood the viewport draws: the <see cref="GetLayeredMood"/>, without its canvas while <see cref="ShowCanvas"/> is off.</summary>
    public LightingMood GetDrawnMood()
    {
        if (IsCreating)
        {
            return GetWorkshopMood();
        }

        LightingMood drawn = GetLayeredMood();
        if (!ShowCanvas)
        {
            drawn.Canvas = null;
        }

        return drawn;
    }

    /// <summary>The look of a creator (owner, 2026-11-27): a dark room, no sky, sun, moon, stars, fog or canvas, lit by the work light and a little ambient.</summary>
    public static LightingMood GetWorkshopMood()
    {
        Vector3 dark = new(0.012f, 0.011f, 0.01f);
        return new LightingMood
        {
            Ambient = 0.55f,
            SunIntensity = 0,
            MoonIntensity = 0,
            SunDiscIntensity = 0,
            MoonDiscIntensity = 0,
            SunGlow = 0,
            MoonCorona = 0,
            StarIntensity = 0,
            SkyZenith = dark,
            SkyHorizon = dark,
            SkyGround = dark,
            SkyBandColor = dark,
            SkyMaskStrength = 0,
        };
    }

    /// <summary>
    /// The mood built as the game builds it: the defaults, the environment an editor has open or else the scene's, at <see cref="Hour"/>, with the sun and moon on the scene's path, the lens the main
    /// camera names, then the values the mood file names, or, when no mood file is open, the values the View tab's
    /// <see cref="Mood"/> changes from the defaults. A file that can't be read is left out.
    /// </summary>
    public LightingMood GetLayeredMood()
    {
        World world = Scene.Game.World;
        LightingMood layered = new();
        string? environmentPath = EnvironmentPath ?? SceneEnvironment.Find(world);
        if (Load(environmentPath, RenderingJsonContext.Default.LightingEnvironment) is { } environment)
        {
            environment.Apply(Hour, layered);
        }

        SunPath? sunPath = SceneEnvironment.FindSunPath(world);
        sunPath?.Apply(Day, Hour, layered);

        string? lensPath = MainCamera.FindLens(world);
        if (Load(lensPath, RenderingJsonContext.Default.CameraLens) is { } lens)
        {
            lens.Values.Apply(layered);
        }

        MoodOverride? file = LoadMood(MoodPath);
        if (file is null)
        {
            LayChangedValues(layered);
        }
        else
        {
            file.Apply(layered);
        }

        return layered;
    }

    /// <summary>Writes onto a mood the values of <see cref="Mood"/> that differ from the defaults.</summary>
    private void LayChangedValues(LightingMood layered)
    {
        LightingMood defaults = new();
        foreach (MoodValue value in MoodValues.All)
        {
            LightingMood probe = defaults with { };
            value.Copy(Mood, probe);
            if (probe != defaults)
            {
                value.Copy(Mood, layered);
            }
        }
    }

    private MoodOverride? LoadMood(string? path)
    {
        return Load(path, RenderingJsonContext.Default.MoodOverride);
    }

    /// <summary>A file read once and kept until content changes; null for none named or one that can't be read.</summary>
    private T? Load<T>(string? path, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        if (_looks.TryGetValue(path, out object? kept))
        {
            return kept as T;
        }

        T? loaded = null;
        try
        {
            loaded = Scene.Content.Load(path, typeInfo);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or InvalidOperationException)
        {
            loaded = null;
        }

        _looks[path] = loaded;
        return loaded;
    }

    private void HandleContentChanged(string fullPath)
    {
        _looks.Clear();
    }

    /// <summary>Starts a scene with an environment at its start hour; one without keeps the hour shown.</summary>
    private void HandleSceneOpened()
    {
        _looks.Clear();
        World world = Scene.Game.World;
        float? start = null;
        world.Query(in Environments, (ref SceneEnvironment environment) =>
        {
            start ??= environment.StartHour;
        });
        if (start is float hour)
        {
            Hour = hour;
        }
    }
}
