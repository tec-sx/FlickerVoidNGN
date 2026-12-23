using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Lens;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Lights;

/// <summary>
/// How a scene is lit and finished: the sun and moon, the ambient light, the sky's colours, the fog and haze, the screen-space
/// shadows, the canvas and the post-processing grade; neutral grading by default. Framework builds it each frame from the mood's
/// layers and hands it to the renderer; pictures are handles in the texture table.
/// </summary>
public sealed class LightingMood
{
    /// <summary>The direction the sunlight travels, in world space, of any length.</summary>
    public Vector3 SunDirection = Vector3.Normalize(new Vector3(-0.4f, -0.8f, -0.45f));

    /// <summary>The share of light that reaches every surface, from 0 to 1; the sun lights the rest.</summary>
    public float Ambient = 0.35f;

    /// <summary>
    /// How far from the camera the sun casts shadows through its shadow map, in world units; 0 turns them off. Traced shadows
    /// reach as far as the scene does.
    /// </summary>
    public float SunShadowDistance = 30;

    /// <summary>The sun's width in degrees, which softens traced shadows the farther they fall from their casters.</summary>
    public float SunAngle = 1;

    /// <summary>The color of the sun's light, linear.</summary>
    public Vector3 SunColor = Vector3.One;

    /// <summary>How strong the sun's light is, times its color; 1 lights as the sun always has.</summary>
    public float SunIntensity = 1;

    /// <summary>The direction the moonlight travels, in world space, of any length; the sun's path turns it with the day.</summary>
    public Vector3 MoonDirection = Vector3.Normalize(new Vector3(0.4f, 0.8f, 0.45f));

    /// <summary>The color of the full moon's light, linear.</summary>
    public Vector3 MoonColor = new Vector3(0.55f, 0.65f, 0.9f);

    /// <summary>How strong the full moon's light is, times its color; a moon less than full lights less.</summary>
    public float MoonIntensity = 0.25f;

    /// <summary>The sky's color overhead, as it looks on screen whatever the grade, linear.</summary>
    public Vector3 SkyZenith = new Vector3(0.0394f, 0.0872f, 0.1332f);

    /// <summary>The sky's color at the horizon, as it looks on screen, linear.</summary>
    public Vector3 SkyHorizon = new Vector3(0.2578f, 0.2373f, 0.1643f);

    /// <summary>The ground's color below the horizon, as it looks on screen, linear; it darkens farther down.</summary>
    public Vector3 SkyGround = new Vector3(0.0203f, 0.0177f, 0.0112f);

    /// <summary>How far above and below the horizon sky and ground blend, as the sine of the height; 0 is a hard line.</summary>
    public float HorizonSoftness = 0.02f;

    /// <summary>The sun's disc's width across the sky, in degrees.</summary>
    public float SunDiscSize = 2;

    /// <summary>How bright the sun's disc is, times the sun's color, as light, so it blooms.</summary>
    public float SunDiscIntensity = 8;

    /// <summary>How bright the glow round the sun is, times the sun's color, as light.</summary>
    public float SunGlow = 0.4f;

    /// <summary>How far from the sun its glow reaches, in degrees.</summary>
    public float SunGlowSize = 25;

    /// <summary>The moon's disc's width across the sky, in degrees.</summary>
    public float MoonDiscSize = 2.5f;

    /// <summary>How bright the lit face of the moon is, times the moon's color, as light.</summary>
    public float MoonDiscIntensity = 2;

    /// <summary>How bright the corona round the moon is, times its color and its lit share, as light.</summary>
    public float MoonCorona = 0.15f;

    /// <summary>The celestial pole the stars turn about, in world space; the sun's path points it north, as high as the latitude.</summary>
    public Vector3 StarPole = Vector3.UnitY;

    /// <summary>How bright the stars are, as light; they show only where the sky is dark.</summary>
    public float StarIntensity = 1;

    /// <summary>How much the scene's painted sky mask shapes the sky, from the plain gradient (0) to the painted one (1).</summary>
    public float SkyMaskStrength = 1;

    /// <summary>The color of the painted sky's band (the mask's green), as it looks on screen, linear.</summary>
    public Vector3 SkyBandColor = new Vector3(0.45f, 0.4f, 0.36f);

    /// <summary>How much of the light crossing a world unit of fog it absorbs or scatters, at and below <see cref="FogHeight"/>; 0 clears the air.</summary>
    public float FogDensity;

    /// <summary>The share of the light fog scatters rather than absorbs, per color channel: white fog glows, black fog only dims.</summary>
    public Vector3 FogColor = Vector3.One;

    /// <summary>
    /// How much fog scatters light onward rather than back, from -1 to 1: above 0 it glows toward the camera when the
    /// light shines from behind what it sees, as in god rays; 0 scatters evenly.
    /// </summary>
    public float FogAnisotropy = 0.3f;

    /// <summary>The height below which fog keeps its full density.</summary>
    public float FogHeight;

    /// <summary>How fast fog thins above <see cref="FogHeight"/>: its density falls by e every 1 / falloff units; 0 keeps it even.</summary>
    public float FogHeightFalloff;

    /// <summary>How far from the camera along the view the fog is lit, in units; beyond it the haze takes over and the fog adds nothing.</summary>
    public float FogRange = 60;

    /// <summary>How far a slow drifting noise breaks the fog up: 0 keeps it even, 1 tears it into wisps. Fog volumes add their own share.</summary>
    public float FogNoise;

    /// <summary>The size of the noise's wisps, in world units.</summary>
    public float FogNoiseScale = 4;

    /// <summary>The way the fog's noise drifts.</summary>
    public Vector3 FogWind = Vector3.Normalize(new Vector3(1, 0, 0.3f));

    /// <summary>How fast the fog's noise drifts, in world units a second.</summary>
    public float FogWindSpeed = 0.4f;

    /// <summary>
    /// How bright the sun's beams are: the air round the focus scatters the sun's light toward the camera wherever the sun reaches
    /// it, so shade cuts shafts out of it (between leaves, past an eave, through a window), up to this share of the sun's light
    /// through thick lit air; 0 draws none.
    /// </summary>
    public float BeamIntensity;

    /// <summary>How far above the focus, in world units, the air that shows the beams reaches, thinning to nothing at the top.</summary>
    public float BeamHeight = 6;

    /// <summary>Tints the light beams, times the sun's colour; white leaves the sun's.</summary>
    public Vector3 BeamColor = Vector3.One;

    /// <summary>
    /// How hard it rains, from 0 (dry) to 1 (a downpour): outdoor surfaces darken and gloss as they wet, and rain streaks fall round
    /// the focus along the fog's wind, as many as the rain is heavy.
    /// </summary>
    public float Rain;

    /// <summary>How much dust floats round the focus, from 0 to 1; the motes show where light falls on them, as in a beam through a window.</summary>
    public float Dust;

    /// <summary>
    /// How fast the haze thickens with the distance beyond its start, as a share of the light it takes per world unit once it has
    /// set in; 0 leaves no haze. The haze melts what lies far from the view's focus into <see cref="HazeColor"/>, cheaply, and the
    /// sky takes it at the horizon.
    /// </summary>
    public float HazeDensity;

    /// <summary>
    /// How far behind the focus the haze begins, along the view, and never nearer the camera than this; it sets in over as long
    /// again (at least a unit).
    /// </summary>
    public float HazeStart = 2;

    /// <summary>The most the haze melts anything into its colour, from 0 to 1.</summary>
    public float HazeMax = 1;

    /// <summary>The height below which the haze keeps its full density.</summary>
    public float HazeHeight;

    /// <summary>How fast the haze thins above <see cref="HazeHeight"/>: its density falls by e every 1 / falloff units; 0 keeps it even.</summary>
    public float HazeHeightFalloff;

    /// <summary>The haze's color as it looks on screen, linear, where it does not follow the sky (see <see cref="HazeFromSky"/>).</summary>
    public Vector3 HazeColor = new Vector3(0.82f, 0.8f, 0.76f);

    /// <summary>How much the haze takes the sky's horizon color in place of <see cref="HazeColor"/>, from 0 to 1.</summary>
    public float HazeFromSky = 1;

    /// <summary>How strongly nearby surfaces darken the ambient and bounced light in creases and corners, from 0 to 1.</summary>
    public float AmbientOcclusion = 1;

    /// <summary>How far ambient occlusion looks for nearby surfaces, in world units: on screen, or along traced rays.</summary>
    public float AmbientOcclusionRadius = 0.5f;

    /// <summary>
    /// The world glossy surfaces reflect, an image of all around in the equirectangular layout (as panoramas and HDRIs are laid
    /// out, its middle row the horizon); none reflects the ambient light and the probes alone.
    /// </summary>
    public TextureHandle Reflection;

    /// <summary>How bright the reflected world is.</summary>
    public float ReflectionIntensity = 1;

    /// <summary>
    /// How far toward the sun contact shadows look for small blockers the shadow map misses; 0 turns them off. Traced sun shadows
    /// need none.
    /// </summary>
    public float ContactShadowLength = 0.3f;

    /// <summary>How much of the sun's light a cast shadow takes away, from 0 (none) to 1 (all of it, the default).</summary>
    public float ShadowDarkness = 1;

    /// <summary>The colour all light in the sun's shadow is multiplied by, as deep as the shadow is; white leaves it as it is.</summary>
    public Vector3 ShadowColor = Vector3.One;

    /// <summary>How much of the image is replaced by its blurred glow, from 0 to 1.</summary>
    public float Bloom;

    /// <summary>How much of each smaller bloom level the upsample keeps: 0 leaves only the tight glow, 1 the widest.</summary>
    public float BloomRadius = 0.85f;

    /// <summary>A grey picture of the lens's dirt; where it is bright, the glow shows even with no bloom. None is a clean lens.</summary>
    public TextureHandle Dirt;

    /// <summary>How strongly the dirt takes the light, from 0 (clean) to 1.</summary>
    public float DirtAmount = 1;

    /// <summary>How much the vignette takes the paint's edges, from 0 (none) to 1 (all of its colour).</summary>
    public float VignetteIntensity;

    /// <summary>How far from the middle the vignette starts, as a share of the distance to the corner.</summary>
    public float VignetteRadius = 0.7f;

    /// <summary>How far past its radius the vignette takes to reach its full strength.</summary>
    public float VignetteSoftness = 0.5f;

    /// <summary>0 follows the screen's shape, 1 is a circle.</summary>
    public float VignetteRoundness = 1;

    /// <summary>What the vignette fades the paint toward, in linear light.</summary>
    public Vector3 VignetteColor = Vector3.Zero;

    /// <summary>The lens's flare; null draws none.</summary>
    public LensFlare? Flare;

    /// <summary>How strongly the flare adds to the image.</summary>
    public float FlareIntensity = 1;

    /// <summary>The light, before the grade, below which nothing flares.</summary>
    public float FlareThreshold = 2;

    /// <summary>How far above the threshold a light takes to flare fully, so the flare comes on softly.</summary>
    public float FlareThresholdRange = 4;

    /// <summary>Scales the light before grading.</summary>
    public float Exposure = 1;

    /// <summary>Spreads colors away from middle grey (above 1) or toward it (below 1).</summary>
    public float Contrast = 1;

    /// <summary>Raises each screen colour to this power after the tonemapper: above 1 deepens the middle tones and shadows and keeps white.</summary>
    public float Power = 1;

    /// <summary>0 turns the image grey, 1 leaves it, above 1 deepens colors.</summary>
    public float Saturation = 1;

    /// <summary>Multiplies the graded colors.</summary>
    public Vector3 Tint = Vector3.One;

    /// <summary>The curve that brings the graded light into the screen's range; Uncharted 2 by default.</summary>
    public Tonemapper Tonemapper = Tonemapper.Uncharted2;

    /// <summary>The graded light the Uncharted 2 curve brings to full white; lower whitens the image sooner.</summary>
    public float WhitePoint = 11.2f;

    /// <summary>The canvas everything is painted on, its picture; none paints on nothing.</summary>
    public TextureHandle Canvas;

    /// <summary>How many times the canvas's picture repeats up the screen, at an orthographic height of 10.</summary>
    public float CanvasTiling = 1;

    /// <summary>How strongly the canvas shows where the paint is thin.</summary>
    public float CanvasIntensity = 1;

    /// <summary>Multiplies the canvas's picture.</summary>
    public Vector3 CanvasTint = Vector3.One;

    /// <summary>
    /// The field of view, in degrees from top to bottom, an orthographic camera sees the sky through, looking level along its
    /// heading, so the sun, moon and stars stand at real directions and move as it turns.
    /// </summary>
    public float SkyFieldOfView = 60;

    /// <summary>How far in front of the focus things start to fall into shadow and burn.</summary>
    public float DepthNearStart = 1;

    /// <summary>How far in front of the focus things take the whole of <see cref="DepthNearAmount"/> and <see cref="DepthNearBurn"/>.</summary>
    public float DepthNearEnd = 6;

    /// <summary>
    /// How much of its direct light (the sun's and the lamps') a near object loses, from 0 (none) to 1 (all, leaving the ambient
    /// light), as if a shadow fell on it.
    /// </summary>
    public float DepthNearAmount;

    /// <summary>How much a near object is burned, as a photographer burns a print in: mid-tones sink and colours deepen, highlights hold; from 0 to 1.</summary>
    public float DepthNearBurn;

    /// <summary>How far behind the focus things start to lose their colour.</summary>
    public float DepthFarStart = 2;

    /// <summary>How far behind the focus things lose the whole of <see cref="DepthFarAmount"/> of their colour.</summary>
    public float DepthFarEnd = 20;

    /// <summary>How much of their colour the farthest things lose, from 0 (none) to 1 (all, leaving their luminance).</summary>
    public float DepthFarAmount;

    /// <summary>How fast the wind blows, in metres a second, the way <see cref="FogWind"/> says: what sways and what waves goes by it.</summary>
    public float Wind = 2;

    /// <summary>How far gusts take the wind from its mean speed: 0 blows evenly, 1 falls still and blows twice as hard by turns.</summary>
    public float WindGust = 0.4f;

    /// <summary>How far the leaves have turned to their autumn colour, from 0 to 1.</summary>
    public float LeafTurn;

    /// <summary>How many of the leaves have fallen, from 0 to 1.</summary>
    public float LeafFall;

    /// <summary>
    /// Whether the renderer can light with it: every number finite, and a sun and a moon whose directions have a length. The mood's
    /// fields take any number the level above writes, and one that is not finite would stay in the fog's light and the probes for good.
    /// </summary>
    public bool IsWhole()
    {
        bool whole = SunDirection.LengthSquared() > 0;
        whole &= MoonDirection.LengthSquared() > 0;
        whole &= Finite.Is(SunDirection);
        whole &= Finite.Is(Ambient);
        whole &= Finite.Is(SunShadowDistance);
        whole &= Finite.Is(SunAngle);
        whole &= Finite.Is(SunColor);
        whole &= Finite.Is(SunIntensity);
        whole &= Finite.Is(MoonDirection);
        whole &= Finite.Is(MoonColor);
        whole &= Finite.Is(MoonIntensity);
        whole &= Finite.Is(SkyZenith);
        whole &= Finite.Is(SkyHorizon);
        whole &= Finite.Is(SkyGround);
        whole &= Finite.Is(HorizonSoftness);
        whole &= Finite.Is(SunDiscSize);
        whole &= Finite.Is(SunDiscIntensity);
        whole &= Finite.Is(SunGlow);
        whole &= Finite.Is(SunGlowSize);
        whole &= Finite.Is(MoonDiscSize);
        whole &= Finite.Is(MoonDiscIntensity);
        whole &= Finite.Is(MoonCorona);
        whole &= Finite.Is(StarPole);
        whole &= Finite.Is(StarIntensity);
        whole &= Finite.Is(SkyMaskStrength);
        whole &= Finite.Is(SkyBandColor);
        whole &= Finite.Is(FogDensity);
        whole &= Finite.Is(FogColor);
        whole &= Finite.Is(FogAnisotropy);
        whole &= Finite.Is(FogHeight);
        whole &= Finite.Is(FogHeightFalloff);
        whole &= Finite.Is(FogRange);
        whole &= Finite.Is(FogNoise);
        whole &= Finite.Is(FogNoiseScale);
        whole &= Finite.Is(FogWind);
        whole &= Finite.Is(FogWindSpeed);
        whole &= Finite.Is(BeamIntensity);
        whole &= Finite.Is(BeamHeight);
        whole &= Finite.Is(BeamColor);
        whole &= Finite.Is(Rain);
        whole &= Finite.Is(Dust);
        whole &= Finite.Is(HazeDensity);
        whole &= Finite.Is(HazeStart);
        whole &= Finite.Is(HazeMax);
        whole &= Finite.Is(HazeHeight);
        whole &= Finite.Is(HazeHeightFalloff);
        whole &= Finite.Is(HazeColor);
        whole &= Finite.Is(HazeFromSky);
        whole &= Finite.Is(AmbientOcclusion);
        whole &= Finite.Is(AmbientOcclusionRadius);
        whole &= Finite.Is(ReflectionIntensity);
        whole &= Finite.Is(ContactShadowLength);
        whole &= Finite.Is(ShadowDarkness);
        whole &= Finite.Is(ShadowColor);
        whole &= Finite.Is(Bloom);
        whole &= Finite.Is(BloomRadius);
        whole &= Finite.Is(DirtAmount);
        whole &= Finite.Is(VignetteIntensity);
        whole &= Finite.Is(VignetteRadius);
        whole &= Finite.Is(VignetteSoftness);
        whole &= Finite.Is(VignetteRoundness);
        whole &= Finite.Is(VignetteColor);
        whole &= Finite.Is(FlareIntensity);
        whole &= Finite.Is(FlareThreshold);
        whole &= Finite.Is(FlareThresholdRange);
        whole &= Finite.Is(Exposure);
        whole &= Finite.Is(Contrast);
        whole &= Finite.Is(Power);
        whole &= Finite.Is(Saturation);
        whole &= Finite.Is(Tint);
        whole &= Finite.Is(WhitePoint);
        whole &= Finite.Is(CanvasTiling);
        whole &= Finite.Is(CanvasIntensity);
        whole &= Finite.Is(CanvasTint);
        whole &= Finite.Is(SkyFieldOfView);
        whole &= Finite.Is(DepthNearStart);
        whole &= Finite.Is(DepthNearEnd);
        whole &= Finite.Is(DepthNearAmount);
        whole &= Finite.Is(DepthNearBurn);
        whole &= Finite.Is(DepthFarStart);
        whole &= Finite.Is(DepthFarEnd);
        whole &= Finite.Is(DepthFarAmount);
        whole &= Finite.Is(Wind);
        whole &= Finite.Is(WindGust);
        whole &= Finite.Is(LeafTurn);
        whole &= Finite.Is(LeafFall);
        return whole;
    }

    /// <summary>Takes every value of the other mood, as the renderer keeps the last whole mood it was given.</summary>
    public void CopyFrom(LightingMood other)
    {
        SunDirection = other.SunDirection;
        Ambient = other.Ambient;
        SunShadowDistance = other.SunShadowDistance;
        SunAngle = other.SunAngle;
        SunColor = other.SunColor;
        SunIntensity = other.SunIntensity;
        MoonDirection = other.MoonDirection;
        MoonColor = other.MoonColor;
        MoonIntensity = other.MoonIntensity;
        SkyZenith = other.SkyZenith;
        SkyHorizon = other.SkyHorizon;
        SkyGround = other.SkyGround;
        HorizonSoftness = other.HorizonSoftness;
        SunDiscSize = other.SunDiscSize;
        SunDiscIntensity = other.SunDiscIntensity;
        SunGlow = other.SunGlow;
        SunGlowSize = other.SunGlowSize;
        MoonDiscSize = other.MoonDiscSize;
        MoonDiscIntensity = other.MoonDiscIntensity;
        MoonCorona = other.MoonCorona;
        StarPole = other.StarPole;
        StarIntensity = other.StarIntensity;
        SkyMaskStrength = other.SkyMaskStrength;
        SkyBandColor = other.SkyBandColor;
        FogDensity = other.FogDensity;
        FogColor = other.FogColor;
        FogAnisotropy = other.FogAnisotropy;
        FogHeight = other.FogHeight;
        FogHeightFalloff = other.FogHeightFalloff;
        FogRange = other.FogRange;
        FogNoise = other.FogNoise;
        FogNoiseScale = other.FogNoiseScale;
        FogWind = other.FogWind;
        FogWindSpeed = other.FogWindSpeed;
        BeamIntensity = other.BeamIntensity;
        BeamHeight = other.BeamHeight;
        BeamColor = other.BeamColor;
        Rain = other.Rain;
        Dust = other.Dust;
        HazeDensity = other.HazeDensity;
        HazeStart = other.HazeStart;
        HazeMax = other.HazeMax;
        HazeHeight = other.HazeHeight;
        HazeHeightFalloff = other.HazeHeightFalloff;
        HazeColor = other.HazeColor;
        HazeFromSky = other.HazeFromSky;
        AmbientOcclusion = other.AmbientOcclusion;
        AmbientOcclusionRadius = other.AmbientOcclusionRadius;
        Reflection = other.Reflection;
        ReflectionIntensity = other.ReflectionIntensity;
        ContactShadowLength = other.ContactShadowLength;
        ShadowDarkness = other.ShadowDarkness;
        ShadowColor = other.ShadowColor;
        Bloom = other.Bloom;
        BloomRadius = other.BloomRadius;
        Dirt = other.Dirt;
        DirtAmount = other.DirtAmount;
        VignetteIntensity = other.VignetteIntensity;
        VignetteRadius = other.VignetteRadius;
        VignetteSoftness = other.VignetteSoftness;
        VignetteRoundness = other.VignetteRoundness;
        VignetteColor = other.VignetteColor;
        Flare = other.Flare;
        FlareIntensity = other.FlareIntensity;
        FlareThreshold = other.FlareThreshold;
        FlareThresholdRange = other.FlareThresholdRange;
        Exposure = other.Exposure;
        Contrast = other.Contrast;
        Power = other.Power;
        Saturation = other.Saturation;
        Tint = other.Tint;
        Tonemapper = other.Tonemapper;
        WhitePoint = other.WhitePoint;
        Canvas = other.Canvas;
        CanvasTiling = other.CanvasTiling;
        CanvasIntensity = other.CanvasIntensity;
        CanvasTint = other.CanvasTint;
        SkyFieldOfView = other.SkyFieldOfView;
        DepthNearStart = other.DepthNearStart;
        DepthNearEnd = other.DepthNearEnd;
        DepthNearAmount = other.DepthNearAmount;
        DepthNearBurn = other.DepthNearBurn;
        DepthFarStart = other.DepthFarStart;
        DepthFarEnd = other.DepthFarEnd;
        DepthFarAmount = other.DepthFarAmount;
        Wind = other.Wind;
        WindGust = other.WindGust;
        LeafTurn = other.LeafTurn;
        LeafFall = other.LeafFall;
    }

    /// <summary>The depth tone its depth values spell.</summary>
    public DepthFade ToDepthFade()
    {
        return new DepthFade(DepthNearStart, DepthNearEnd, DepthNearAmount, DepthNearBurn, DepthFarStart, DepthFarEnd, DepthFarAmount);
    }

    /// <summary>A copy of the mood with neutral post-processing, for captures that need the light as it is.</summary>
    public LightingMood WithoutPost()
    {
        LightingMood copy = (LightingMood)MemberwiseClone();
        copy.Bloom = 0;
        copy.Exposure = 1;
        copy.Contrast = 1;
        copy.Power = 1;
        copy.Saturation = 1;
        copy.Tint = Vector3.One;
        copy.Tonemapper = Tonemapper.None;
        copy.Canvas = TextureHandle.None;
        copy.Flare = null;
        copy.DepthNearAmount = 0;
        copy.DepthNearBurn = 0;
        copy.DepthFarAmount = 0;
        return copy;
    }
}
