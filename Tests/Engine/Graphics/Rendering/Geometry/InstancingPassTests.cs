using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering.Geometry;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Tests.Rendering.Geometry;

public sealed class InstancingPassTests : IDisposable
{
    private readonly InstancingPassTestsBuilder _builder = new InstancingPassTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ABatchWithoutAProfileStandsStillInTheWind()
    {
        _builder.Build();
        _builder.AddPosts(1, Vector3.Zero);
        _builder.Renderer.Mood.Wind = 30;

        _builder.DrawAndFind(0.9f).Should().BeApproximately(0, 0.04f);
    }

    [Fact]
    public void ASwayingCopyLeansDownwindFromAFootThatStands()
    {
        _builder.Build();
        int row = _builder.AddPosts(1, Vector3.Zero);
        _builder.Batches.Sway[row] = Bending(0.6f);
        _builder.DrawAndFind(0.7f).Should().BeApproximately(0, 0.04f, "there is no wind yet");

        _builder.Renderer.Mood.Wind = 30;

        _builder.DrawAndFind(0.1f).Should().BeApproximately(0, 0.07f);
        _builder.DrawAndFind(0.7f).Should().BeGreaterThan(0.12f);
        float.IsNaN(_builder.DrawAndFind(0.99f)).Should().BeTrue("it keeps its length, so its top comes down as it leans");
    }

    [Fact]
    public void ABatchDrawsTheLevelItsSizeOnScreenAsksForAndKeepsItWithinAMargin()
    {
        _builder.Build();
        int row = _builder.AddPosts(3, Vector3.Zero);
        _builder.Batches.DetailScale[row] = 1;

        // A post is a metre and a bit across its ball: half the view at 2 metres, a quarter at 4.
        LevelAt(1.8f).Should().Be(0);
        LevelAt(2.1f).Should().Be(0, "it is within a tenth of the threshold");
        LevelAt(2.6f).Should().Be(1);
        LevelAt(2.0f).Should().Be(1, "it comes back only past the margin");
        LevelAt(1.7f).Should().Be(0);
        LevelAt(9).Should().Be(2);
        _builder.Batches.DetailScale[row] = 8;
        LevelAt(9).Should().Be(0);
    }

    [Fact]
    public void AThinningBatchDrawsItsFirstCopiesLargerOnceItsCoarsestLevelIsTooFine()
    {
        _builder.Build();
        Vector3[] places = new Vector3[16];
        for (int index = 0; index < places.Length; index++)
        {
            places[index] = new Vector3((index % 4) - 1.5f, 0, index / 4);
        }

        int row = _builder.AddPosts(1, places);
        _builder.Batches.DetailScale[row] = 1;
        _builder.Batches.Thins[row] = true;

        _builder.Look(2);
        _builder.Render();
        BatchDraw near = _builder.Renderer.Context.Batches[0];
        _builder.Look(8.2f);
        _builder.Render();
        BatchDraw far = _builder.Renderer.Context.Batches[0];
        _builder.Look(100);
        _builder.Render();
        BatchDraw farthest = _builder.Renderer.Context.Batches[0];

        near.ViewCount.Should().Be(16);
        near.Scales.Should().Be(_builder.Batches.PackScales(row, 1));
        far.ViewCount.Should().BeInRange(4, 5, "a post is an eighth of the view, a quarter of what its last level is for");
        farthest.ViewCount.Should().Be(2, "an eighth is always drawn");
        farthest.Scales.Should().Be(_builder.Batches.PackScales(row, 2));
    }

    [Fact]
    public void ABatchThatCastsNoneAddsNoShadowDraw()
    {
        _builder.Build();
        int row = _builder.AddPosts(1, Vector3.Zero);
        _builder.Render();
        Casting().Should().Be(1);

        _builder.Batches.CastsShadows[row] = false;
        _builder.Render();

        Casting().Should().Be(0);
    }

    [Fact]
    public void AShadowIsTheFinestLevelsWhateverTheViewDraws()
    {
        _builder.Build();
        int row = _builder.AddPosts(2, Vector3.Zero);
        _builder.Batches.DetailScale[row] = 1;
        _builder.Look(20);

        _builder.Render();

        DrawList draws = _builder.Renderer.Context.Draws;
        int first = _builder.Renderer.Context.BatchDrawStart;
        draws.Part[first].Should().Be(1);
        draws.Casts[first].Should().BeFalse();
        draws.Part[first + 1].Should().Be(0);
        draws.Casts[first + 1].Should().BeTrue();
        draws.InView[first + 1].Should().BeFalse();
    }

    [Fact]
    public void WhatTouchesAPlantPushesItAsideAndItStandsUpAgain()
    {
        _builder.Build();
        SwayProfile sway = Bending(0);
        sway.Touch = 1;
        int row = _builder.AddPosts(1, Vector3.Zero);
        _builder.Batches.Sway[row] = sway;
        float before = _builder.DrawAndFind(0.9f);
        _builder.Scene.Touches.Add(new Vector3(-0.3f, 0, 0), 0.5f, Vector3.Zero);
        _builder.Scene.Time += 0.05;

        float touched = _builder.DrawAndFind(0.6f);
        _builder.Scene.Touches.Clear();
        for (int frame = 0; frame < 45; frame++)
        {
            _builder.Scene.Time += 0.1;
            _builder.Render();
        }

        float after = _builder.DrawAndFind(0.9f);
        touched.Should().BeGreaterThan(before + 0.2f);
        after.Should().BeApproximately(before, 0.02f);
    }

    private static SwayProfile Bending(float bend)
    {
        SwayProfile sway = SwayProfile.Still;
        sway.Bend = bend;
        sway.Height = 1;
        sway.Radius = 0.1f;
        return sway;
    }

    private int LevelAt(float height)
    {
        _builder.Look(height);
        _builder.Render();
        return _builder.Renderer.Context.Batches[0].Level;
    }

    private int Casting()
    {
        DrawList draws = _builder.Renderer.Context.Draws;
        int casting = 0;
        for (int draw = _builder.Renderer.Context.BatchDrawStart; draw < draws.Count; draw++)
        {
            if (draws.Casts[draw])
            {
                casting++;
            }
        }

        return casting;
    }
}
