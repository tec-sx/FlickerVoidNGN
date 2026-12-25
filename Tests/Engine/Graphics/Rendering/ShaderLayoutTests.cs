using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Rendering.Decals;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Geometry;
using Straylight.Engine.Graphics.Rendering.Lens;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Rendering.Probes;
using Straylight.Engine.Graphics.Rendering.Shadows;
using Straylight.Engine.Graphics.Rendering.Skinning;
using Straylight.Engine.Graphics.Rendering.Sky;
using Straylight.Engine.Graphics.Rendering.Water;
using Straylight.Engine.Graphics.Scene;


namespace Straylight.Engine.Graphics.Tests.Rendering;

/// <summary>The structs the renderer writes for its shaders hold the bytes the shaders read, in the sizes their HLSL counterparts expect.</summary>
public sealed class ShaderLayoutTests
{
    [Fact]
    public void FrameDataIsTheSizeFrameHlslReads()
    {
        Marshal.SizeOf<FrameData>().Should().Be(FrameData.Size).And.Be(800);
        Marshal.OffsetOf<FrameData>("AccelerationStructure").ToInt32().Should().Be(508);
        Marshal.OffsetOf<FrameData>("Behind").ToInt32().Should().Be(592);
        Marshal.OffsetOf<FrameData>("SunShadow").ToInt32().Should().Be(132);
        Marshal.OffsetOf<FrameData>("Probes").ToInt32().Should().Be(156);
        Marshal.OffsetOf<FrameData>("Joints").ToInt32().Should().Be(624);
        Marshal.OffsetOf<FrameData>("GroundColor").ToInt32().Should().Be(640);
        Marshal.OffsetOf<FrameData>("GroundColorRect").ToInt32().Should().Be(656);
        Marshal.OffsetOf<FrameData>("Water").ToInt32().Should().Be(644);
        Marshal.OffsetOf<FrameData>("Parallax").ToInt32().Should().Be(648);
        Marshal.OffsetOf<FrameData>("DecalsOffset").ToInt32().Should().Be(652);
        Marshal.OffsetOf<FrameData>("DecalClusters").ToInt32().Should().Be(716);
        Marshal.OffsetOf<FrameData>("WindAlong").ToInt32().Should().Be(672);
        Marshal.OffsetOf<FrameData>("TouchMap").ToInt32().Should().Be(712);
        Marshal.OffsetOf<FrameData>("Focus").ToInt32().Should().Be(736);
    }

    [Fact]
    public void ADrawRecordIsTheSizeDrawHlslReads()
    {
        Marshal.SizeOf<GpuDraw>().Should().Be(GpuDraw.Size).And.Be(272);
        Marshal.OffsetOf<GpuDraw>("Vertices").ToInt32().Should().Be(160);
        Marshal.OffsetOf<GpuDraw>("Center").ToInt32().Should().Be(196);
        Marshal.OffsetOf<GpuDraw>("Skin").ToInt32().Should().Be(212);
        Marshal.OffsetOf<GpuDraw>("Morphs").ToInt32().Should().Be(228);
        Marshal.OffsetOf<GpuDraw>("Attributes").ToInt32().Should().Be(172);
        Marshal.OffsetOf<GpuDraw>("FirstVertex").ToInt32().Should().Be(232);
        Marshal.OffsetOf<GpuDraw>("Bend").ToInt32().Should().Be(240);
        Marshal.OffsetOf<GpuDraw>("Sway").ToInt32().Should().Be(256);
        Marshal.OffsetOf<GpuDraw>("Carrier").ToInt32().Should().Be(260);
    }

    [Fact]
    public void ADecalIsTheSizeDecalHlslReads()
    {
        Marshal.SizeOf<GpuDecal>().Should().Be(GpuDecal.Size).And.Be(64);
        Marshal.OffsetOf<GpuDecal>("Material").ToInt32().Should().Be(48);
        Marshal.OffsetOf<GpuDecal>("TilingX").ToInt32().Should().Be(60);
    }

    [Fact]
    public void ALightIsTheSizeLightHlslReads()
    {
        Marshal.SizeOf<GpuLight>().Should().Be(GpuLight.Size).And.Be(80);
        Marshal.SizeOf<ClusterRange>().Should().Be(8);
    }

    [Fact]
    public void WaterIsTheSizeWaterHlslReads()
    {
        Marshal.SizeOf<WaterWaves>().Should().Be(256);
        Marshal.SizeOf<WaterLookValues>().Should().Be(112);
        Marshal.SizeOf<GpuWater>().Should().Be(GpuWater.Size).And.Be(448);
        Marshal.OffsetOf<GpuWater>("Level").ToInt32().Should().Be(368);
        Marshal.OffsetOf<GpuWater>("Map").ToInt32().Should().Be(400);
        Marshal.OffsetOf<GpuWater>("Origin").ToInt32().Should().Be(432);
        Marshal.SizeOf<GpuWaterFrame>().Should().Be(GpuWaterFrame.Size).And.Be(320);
        Marshal.OffsetOf<GpuWaterFrame>("Canvas").ToInt32().Should().Be(196);
        Marshal.OffsetOf<GpuWaterFrame>("Time").ToInt32().Should().Be(220);
        Marshal.OffsetOf<GpuWaterFrame>("WetHeight").ToInt32().Should().Be(240);
        Marshal.OffsetOf<GpuWaterFrame>("Touches").ToInt32().Should().Be(280);
        Marshal.OffsetOf<GpuWaterFrame>("Near").ToInt32().Should().Be(300);
        Marshal.SizeOf<GpuTouch>().Should().Be(GpuTouch.Size).And.Be(32);
        Marshal.SizeOf<WaterConstants>().Should().Be(12);
    }

    [Fact]
    public void PushConstantsAreTheSizeTheirShadersRead()
    {
        Marshal.SizeOf<SceneConstants>().Should().Be(16);
        Marshal.SizeOf<LightingConstants>().Should().Be(40);
        Marshal.SizeOf<ScreenShadowConstants>().Should().Be(8);
        Marshal.SizeOf<Grading>().Should().Be(36);
        Marshal.SizeOf<PostConstants>().Should().Be(128);
        Marshal.OffsetOf<PostConstants>("CanvasTint").ToInt32().Should().Be(64);
        Marshal.OffsetOf<PostConstants>("VignetteColor").ToInt32().Should().Be(112);
        Marshal.SizeOf<BloomConstants>().Should().Be(32);
        Marshal.SizeOf<SkyConstants>().Should().Be(76);
        Marshal.OffsetOf<SkyConstants>("CanvasTint").ToInt32().Should().Be(48);
        Marshal.SizeOf<ShadowConstants>().Should().Be(76);
        Marshal.SizeOf<DepthFadeConstants>().Should().Be(44);
        Marshal.SizeOf<LightCullConstants>().Should().Be(80);
        Marshal.SizeOf<LightBeamConstants>().Should().Be(32);
        Marshal.SizeOf<WeatherConstants>().Should().Be(64);
        Marshal.SizeOf<OutlineConstants>().Should().Be(8);
        Marshal.SizeOf<DebugViewConstants>().Should().Be(16);
        Marshal.SizeOf<OverlayConstants>().Should().Be(28);
        Marshal.SizeOf<SkinningConstants>().Should().Be(72);
        Marshal.SizeOf<UpscaleMaskConstants>().Should().Be(32);
        Marshal.SizeOf<DenoiseGuideConstants>().Should().Be(16);
        Marshal.SizeOf<FlareConstants>().Should().Be(100);
        Marshal.OffsetOf<FlareConstants>("CenterColor").ToInt32().Should().Be(64);
        Marshal.OffsetOf<FlareConstants>("EdgeColor").ToInt32().Should().Be(80);
        Marshal.SizeOf<GlareConstants>().Should().Be(40);
        Marshal.SizeOf<GpuFlareGhost>().Should().Be(GpuFlareGhost.Size);
        Marshal.SizeOf<GpuIndoor>().Should().Be(GpuIndoor.Size);
    }

    [Fact]
    public void SkinnedCopiesAreTheSizeSkinnedCopyHlslReads()
    {
        Marshal.SizeOf<GpuSkinnedCopy>().Should().Be(GpuSkinnedCopy.Size).And.Be(120);
    }

    [Fact]
    public void FogIsTheSizeLightingHlslReads()
    {
        Marshal.SizeOf<GpuFogHeader>().Should().Be(GpuFogHeader.Size).And.Be(32);
        Marshal.SizeOf<GpuFogVolume>().Should().Be(GpuFogVolume.Size).And.Be(112);
        Marshal.OffsetOf<GpuFogVolume>("Drift").ToInt32().Should().Be(96);
    }

    [Fact]
    public void AShadowIsTheSizeShadowHlslReads()
    {
        Marshal.SizeOf<GpuShadow>().Should().Be(GpuShadow.Size).And.Be(96);
    }

    [Fact]
    public void TheSkyIsTheSizeSkyHlslReads()
    {
        Marshal.SizeOf<GpuSky>().Should().Be(GpuSky.Size).And.Be(160);
    }
}
