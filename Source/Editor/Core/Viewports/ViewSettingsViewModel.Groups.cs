using System.Globalization;

using Straylight.Editor.Core.Inspector;
using M = Straylight.Framework.Direction.Moods.MoodValues;

namespace Straylight.Editor.Core.Viewports;

/// <summary>The View tab's browsing order, concise labels and units, independent of file and palette order.</summary>
public sealed partial class ViewSettingsViewModel
{
    private readonly ViewSettingsGroup _general = new ViewSettingsGroup("General", "Visible", "", canvas: true);
    private readonly ViewSettingsGroup _sun = new ViewSettingsGroup("Sun", "Sun", "");
    private readonly ViewSettingsGroup _moon = new ViewSettingsGroup("Moon", "Moon", "");
    private bool _canvasShown;

    private ViewSettingsGroup[] MakeGroups()
    {
        _general.Add(Fields[M.Ambient]);
        _general.Add(Fields[M.AmbientOcclusion], "Occlusion");
        _general.Add(Fields[M.AmbientOcclusionRadius], "Occlusion radius", "m");

        _sun.Add(Fields[M.SunDirection], "Direction");
        _sun.Add(Fields[M.SunColor], "Sun color");
        _sun.Add(Fields[M.SunIntensity], "Intensity");
        _sun.Add(Fields[M.SunShadowDistance], "Shadow distance", "m");
        _sun.Add(Fields[M.SunAngle], "Angle", "°");
        _sun.Add(Fields[M.SunDiscSize], "Disc size", "°");
        _sun.Add(Fields[M.SunDiscIntensity], "Disc intensity");
        _sun.Add(Fields[M.SunGlow], "Glow");
        _sun.Add(Fields[M.SunGlowSize], "Glow size", "°");
        ViewSettingsGroup shadows = _sun.Section("Shadows", "Shading", "Contact · Darkness · Color");
        shadows.Add(Fields[M.ContactShadowLength], "Contact length", "m");
        shadows.Add(Fields[M.ShadowDarkness], "Darkness");
        shadows.Add(Fields[M.ShadowColor], "Shadow color");

        _moon.IsExpanded = true;
        _moon.Add(Fields[M.MoonDirection], "Direction");
        _moon.Add(Fields[M.MoonColor], "Moon color");
        _moon.Add(Fields[M.MoonIntensity], "Intensity");
        ViewSettingsGroup disc = _moon.Section("Disc", "Moon", "Size · Intensity · Corona");
        disc.Add(Fields[M.MoonDiscSize], "Size", "°");
        disc.Add(Fields[M.MoonDiscIntensity], "Intensity");
        disc.Add(Fields[M.MoonCorona], "Corona");

        ViewSettingsGroup sky = new ViewSettingsGroup("Sky", "Sky", "Zenith · Horizon · Ground");
        sky.IsExpanded = true;
        sky.Add(Fields[M.SkyZenith], "Zenith");
        sky.Add(Fields[M.SkyHorizon], "Horizon");
        sky.Add(Fields[M.SkyGround], "Ground");
        sky.Add(Fields[M.HorizonSoftness], "Softness");
        ViewSettingsGroup backdrop = sky.Section("Backdrop", "Environment", "Mask · Stars · Reflection");
        backdrop.Add(Fields[M.SkyBandColor], "Band color");
        backdrop.Add(Fields[M.SkyMaskStrength], "Mask strength");
        backdrop.Add(Fields[M.StarPole], "Star pole");
        backdrop.Add(Fields[M.StarIntensity], "Star intensity");
        backdrop.Add(Fields[M.Reflection]);
        backdrop.Add(Fields[M.ReflectionIntensity], "Reflection intensity");

        ViewSettingsGroup fog = new ViewSettingsGroup("Fog & Weather", "Weather", "Fog · Rain · Dust · Haze");
        fog.Add(Fields[M.FogColor], "Fog color");
        fog.Add(Fields[M.FogDensity], "Fog density", "/m");
        fog.Add(Fields[M.Rain]);
        fog.Add(Fields[M.Dust]);
        ViewSettingsGroup volume = fog.Section("Fog", "Fog", "Height · Range · Noise · Wind");
        volume.Add(Fields[M.FogAnisotropy], "Anisotropy");
        volume.Add(Fields[M.FogHeight], "Height", "m");
        volume.Add(Fields[M.FogHeightFalloff], "Height falloff", "/m");
        volume.Add(Fields[M.FogRange], "Range", "m");
        volume.Add(Fields[M.FogNoise], "Noise");
        volume.Add(Fields[M.FogNoiseScale], "Noise scale", "m");
        volume.Add(Fields[M.FogWind], "Wind");
        volume.Add(Fields[M.FogWindSpeed], "Wind speed", "m/s");
        ViewSettingsGroup haze = fog.Section("Haze", "Sky", "Density · Start · Height · Color");
        haze.Add(Fields[M.HazeColor], "Haze color");
        haze.Add(Fields[M.HazeDensity], "Density", "/m");
        haze.Add(Fields[M.HazeStart], "Start", "m");
        haze.Add(Fields[M.HazeMax], "Maximum");
        haze.Add(Fields[M.HazeHeight], "Height", "m");
        haze.Add(Fields[M.HazeHeightFalloff], "Height falloff", "/m");
        haze.Add(Fields[M.HazeFromSky], "From sky");
        ViewSettingsGroup wind = fog.Section("Wind", "Fog", "Speed · Gusts · Leaves");
        wind.Add(Fields[M.Wind], "Speed", "m/s");
        wind.Add(Fields[M.WindGust], "Gusts");
        wind.Add(Fields[M.LeafTurn], "Leaves turned");
        wind.Add(Fields[M.LeafFall], "Leaves fallen");
        ViewSettingsGroup beams = fog.Section("Beams", "Sun", "Color · Intensity · Height");
        beams.Add(Fields[M.BeamColor], "Beam color");
        beams.Add(Fields[M.BeamIntensity], "Intensity");
        beams.Add(Fields[M.BeamHeight], "Height", "m");

        ViewSettingsGroup grade = new ViewSettingsGroup("Grade", "Grade", "Exposure · Contrast · Tint");
        grade.Add(Fields[M.Exposure]);
        grade.Add(Fields[M.Contrast]);
        grade.Add(Fields[M.Saturation]);
        grade.Add(Fields[M.Tint]);
        grade.Add(Fields[M.Power]);
        grade.Add(Fields[M.Tonemapper]);
        grade.Add(Fields[M.WhitePoint], "White point");

        ViewSettingsGroup lens = new ViewSettingsGroup("Lens", "Lens", "Effects · Depth · Canvas");
        lens.Add(Fields[M.SkyFieldOfView], "Sky field of view", "°");
        ViewSettingsGroup bloom = lens.Section("Bloom", "Effects", "Radius · Dirt");
        bloom.Add(Fields[M.Bloom]);
        bloom.Add(Fields[M.BloomRadius], "Radius");
        bloom.Add(Fields[M.Dirt]);
        bloom.Add(Fields[M.DirtAmount], "Dirt amount");
        ViewSettingsGroup vignette = lens.Section("Vignette", "Shading", "Intensity · Radius · Color");
        vignette.Add(Fields[M.VignetteIntensity], "Intensity");
        vignette.Add(Fields[M.VignetteRadius], "Radius");
        vignette.Add(Fields[M.VignetteSoftness], "Softness");
        vignette.Add(Fields[M.VignetteRoundness], "Roundness");
        vignette.Add(Fields[M.VignetteColor], "Color");
        ViewSettingsGroup flare = lens.Section("Flare", "Sun", "Asset · Intensity · Threshold");
        flare.Add(Fields[M.Flare], "Asset");
        flare.Add(Fields[M.FlareIntensity], "Intensity");
        flare.Add(Fields[M.FlareThreshold], "Threshold");
        flare.Add(Fields[M.FlareThresholdRange], "Threshold range");
        ViewSettingsGroup depth = lens.Section("Depth", "DepthFade", "Near · Far");
        depth.Add(Fields[M.DepthNearStart], "Near start", "m");
        depth.Add(Fields[M.DepthNearEnd], "Near end", "m");
        depth.Add(Fields[M.DepthNearAmount], "Near amount");
        depth.Add(Fields[M.DepthNearBurn], "Near burn");
        depth.Add(Fields[M.DepthFarStart], "Far start", "m");
        depth.Add(Fields[M.DepthFarEnd], "Far end", "m");
        depth.Add(Fields[M.DepthFarAmount], "Far amount");
        ViewSettingsGroup canvas = lens.Section("Canvas", "Canvas", "Texture · Tiling · Tint");
        canvas.Add(Fields[M.Canvas], "Texture");
        canvas.Add(Fields[M.CanvasTiling], "Tiling");
        canvas.Add(Fields[M.CanvasIntensity], "Intensity");
        canvas.Add(Fields[M.CanvasTint], "Tint");

        return new ViewSettingsGroup[] { _general, _sun, _moon, sky, fog, grade, lens };
    }

    internal void ShowPreviewStatus(bool canvasShown)
    {
        _canvasShown = canvasShown;
        string canvas = canvasShown ? "Canvas on" : "Canvas off";
        _general.Summary = canvas + " · Ambient " + Format(M.Ambient);
    }

    private void UpdateSummaries()
    {
        ShowPreviewStatus(_canvasShown);
        _sun.Summary = "Intensity " + Format(M.SunIntensity) + " · " + Format(M.SunShadowDistance) + " m";
        _moon.Summary = "Intensity " + Format(M.MoonIntensity);
    }

    private string Format(int value)
    {
        NumberFieldViewModel number = (NumberFieldViewModel)Fields[value];
        return number.Value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
