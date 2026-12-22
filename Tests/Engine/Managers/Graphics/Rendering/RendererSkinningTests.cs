using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Debug;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

/// <summary>
/// The renderer's skinning: meshes moved by the poses their rows name, skinned before they are drawn or, as instanced skins, as they
/// are drawn; drawn, shadowed, outlined and moving as their poses say.
/// </summary>
public sealed class RendererSkinningTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;

    // Columns of the picture, 16 pixels a unit from x = 0 at the middle: on the floor three quarters of a unit left of its middle,
    // which it leaves when posed a unit right, and a unit and a half right, beyond its edge, which it reaches when posed so.
    private const int LeftOfMiddle = 20;
    private const int BeyondRightEdge = 56;

    // Half a unit right and left of the middle, where a square half a unit up at x = 0 and at x = -1 casts its shadow from a sun
    // slanted to +x.
    private const int RightOfMiddle = 40;
    private const int HalfLeft = 24;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PosesASkinnedMeshByItsJoints()
    {
        Renderer renderer = _builder.Build();
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 1, 1);

        uint[] bound = _builder.Render();
        _builder.Scene.Meshes.Pose[row] = Pose(new Vector3(1, 0, 0), true);
        uint[] posed = _builder.Render();

        RedAt(bound, LeftOfMiddle).Should().BeGreaterThan(60, "the bind pose covers the floor's own place");
        RedAt(bound, BeyondRightEdge).Should().BeLessThan(10);
        RedAt(posed, LeftOfMiddle).Should().BeLessThan(10, "the joint moved every vertex a unit right");
        RedAt(posed, BeyondRightEdge).Should().BeGreaterThan(60);
        renderer.Statistics.Posed.Should().Be(1);
        renderer.Statistics.Skinned.Should().Be(1);
    }

    [Fact]
    public void PosesASkinnedMeshByJointsLentToThePalette()
    {
        _builder.Build();
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 1, 1);
        Vector4[] owned = new Vector4[2];
        owned[0] = new Vector4(0, 0, 0, 1);
        owned[1] = new Vector4(0.5f, 0, 0, 0);
        SkinPalette skins = _builder.Scene.Skins;
        skins.Begin();
        skins.Reserve(1, false, true, 0);
        _builder.Scene.Meshes.Pose[row] = skins.Lend(owned, 1, null, true, 0);

        uint[] posed = _builder.Render();

        RedAt(posed, LeftOfMiddle).Should().BeLessThan(10, "the lent joint moved every vertex a unit right");
        RedAt(posed, BeyondRightEdge).Should().BeGreaterThan(60);
    }

    [Fact]
    public void DrawsTheBindPoseWhenThePoseLacksAJointTheSkinNames()
    {
        Renderer renderer = _builder.Build();
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 2, 1);

        _builder.Scene.Meshes.Pose[row] = Pose(new Vector3(1, 0, 0), true);
        uint[] pixels = _builder.Render();

        RedAt(pixels, LeftOfMiddle).Should().BeGreaterThan(60, "the skin names joint 1, which the pose of one joint lacks");
        renderer.Statistics.Posed.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawsTheBindPoseWhenThePoseHoldsANumberThatIsNotFinite(bool instanced)
    {
        Renderer renderer = _builder.Build();
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 1, 1);
        if (instanced)
        {
            _builder.Scene.Meshes.Flags[row] = MeshFlags.InstancedSkin;
        }

        int pose = Pose(new Vector3(1, 0, 0), true);
        Span<Vector4> joints = _builder.Scene.Skins.GetJoints(pose);
        joints[1].Y = float.NaN;
        _builder.Scene.Meshes.Pose[row] = pose;
        uint[] odd = _builder.Render();
        int counted = renderer.Context.Odd.Poses;
        _builder.Scene.Meshes.Pose[row] = Pose(new Vector3(1, 0, 0), true);
        uint[] posed = _builder.Render();

        RedAt(odd, LeftOfMiddle).Should().BeGreaterThan(60, "a pose that is not whole moves nothing");
        counted.Should().Be(1);
        RedAt(posed, LeftOfMiddle).Should().BeLessThan(10, "the whole pose moves the floor a unit right again");
        RedAt(posed, BeyondRightEdge).Should().BeGreaterThan(60);
        renderer.Context.Odd.Poses.Should().Be(0);
    }

    [Fact]
    public void DrawsTheBindPoseWhenAnInstancedSkinsPoseLacksAJointTheSkinNames()
    {
        Renderer renderer = _builder.Build();
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 2, 1);
        _builder.Scene.Meshes.Flags[row] = MeshFlags.InstancedSkin;

        _builder.Scene.Meshes.Pose[row] = Pose(new Vector3(1, 0, 0), true);
        uint[] pixels = _builder.Render();

        RedAt(pixels, LeftOfMiddle).Should().BeGreaterThan(60, "the skin names joint 1, which the pose of one joint lacks");
        renderer.Statistics.InstancedSkins.Should().Be(0);
        renderer.Statistics.Posed.Should().Be(0);
    }

    [Fact]
    public void SkinsAPoseAgainOnlyWhenItChanges()
    {
        Renderer renderer = _builder.Build();
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 1, 1);
        Vector3 right = new Vector3(1, 0, 0);

        _builder.Scene.Meshes.Pose[row] = Pose(right, true);
        _builder.Render();
        int firstSkinned = renderer.Statistics.Skinned;
        _builder.Scene.Meshes.Pose[row] = Pose(right, false);
        uint[] held = _builder.Render();
        int heldSkinned = renderer.Statistics.Skinned;
        int heldPosed = renderer.Statistics.Posed;
        _builder.Scene.Meshes.Pose[row] = Pose(Vector3.Zero, true);
        uint[] changed = _builder.Render();
        int changedSkinned = renderer.Statistics.Skinned;

        firstSkinned.Should().Be(1);
        heldSkinned.Should().Be(0, "the pose did not change, so the vertices skinned the frame before still hold it");
        heldPosed.Should().Be(1);
        RedAt(held, BeyondRightEdge).Should().BeGreaterThan(60, "it is still drawn in its pose");
        changedSkinned.Should().Be(1);
        RedAt(changed, BeyondRightEdge).Should().BeLessThan(10, "the changed pose put it back");
    }

    [Fact]
    public void MovesAVertexByItsMorphsWeight()
    {
        _builder.Build();
        ModelFileWriter model = new ModelFileWriter();
        model.Morph("Lean");
        ModelFileWriter.Part floor = RendererTestsBuilder.AddFloor(model);
        floor.Skin = MakeSkin(4, 0, 0);
        floor.MorphStarts = new int[] { 0, 1, 2, 3, 4 };
        for (int corner = 0; corner < 4; corner++)
        {
            floor.Deltas.Add(new ModelFileWriter.Delta(0, new Vector3(1, 0, 0)));
        }

        MeshHandle mesh = _builder.LoadModel("Leaning", model);
        int row = _builder.Place(mesh, 1, Vector3.Zero);
        _builder.Scene.Meshes.BoundsRadius[row] = 4;

        SkinPalette skins = _builder.Scene.Skins;
        skins.Begin();
        int pose = skins.Reserve(1, false, true, 1);
        SetMove(skins, pose, 0, Vector3.Zero);
        skins.GetMorphs(pose)[0] = 1;
        _builder.Scene.Meshes.Pose[row] = pose;
        uint[] pixels = _builder.Render();

        RedAt(pixels, LeftOfMiddle).Should().BeLessThan(10, "the morph at full weight moved every vertex a unit right");
        RedAt(pixels, BeyondRightEdge).Should().BeGreaterThan(60);
    }

    [Fact]
    public void BlendsNoMoreJointsThanTheRendererAllows()
    {
        Renderer renderer = _builder.Build();
        ModelFileWriter model = new ModelFileWriter();
        ModelFileWriter.Part floor = RendererTestsBuilder.AddFloor(model);
        floor.Skin = MakeSkin(4, 0, 1);
        MeshHandle mesh = _builder.LoadModel("Shared", model);
        int row = _builder.Place(mesh, 1, Vector3.Zero);
        _builder.Scene.Meshes.BoundsRadius[row] = 4;

        SkinPalette skins = _builder.Scene.Skins;
        skins.Begin();
        int pose = skins.Reserve(2, false, true, 0);
        SetMove(skins, pose, 0, Vector3.Zero);
        SetMove(skins, pose, 1, new Vector3(2, 0, 0));
        _builder.Scene.Meshes.Pose[row] = pose;
        uint[] blended = _builder.Render();
        renderer.MaxSkinWeights = 1;
        uint[] strongest = _builder.Render();

        RedAt(blended, LeftOfMiddle).Should().BeLessThan(10, "half of each joint moves every vertex a unit right");
        RedAt(blended, BeyondRightEdge).Should().BeGreaterThan(60);
        RedAt(strongest, LeftOfMiddle).Should().BeGreaterThan(60, "only the stronger joint, which stays, moves the vertices");
        RedAt(strongest, BeyondRightEdge).Should().BeLessThan(10);
    }

    [Fact]
    public void ShadowsWhatAPosedMeshHidesFromTheSun()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        int blocker = PlaceSkinnedFloor(2, new Vector3(0, 0.5f, 0), 1, 0.25f);

        _builder.Scene.Meshes.Pose[blocker] = Pose(Vector3.Zero, true);
        uint[] still = _builder.Render();
        _builder.Scene.Meshes.Pose[blocker] = Pose(new Vector3(-4, 0, 0), true);
        uint[] moved = _builder.Render();

        RedAt(still, RightOfMiddle).Should().BeLessThan(RedAt(moved, RightOfMiddle) - 20, "the posed square shadows this before it moves");
        RedAt(moved, HalfLeft).Should().BeLessThan(RedAt(still, HalfLeft) - 20, "posed a unit left, its shadow follows it");
    }

    [Fact]
    public void TracesWhatAPosedMeshHidesFromTheSunInItsPose()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        int blocker = PlaceSkinnedFloor(2, new Vector3(0, 0.5f, 0), 1, 0.25f);

        _builder.Scene.Meshes.Pose[blocker] = Pose(Vector3.Zero, true);
        uint[] still = _builder.Render();
        _builder.Scene.Meshes.Pose[blocker] = Pose(new Vector3(-4, 0, 0), true);
        uint[] moved = _builder.Render();

        renderer.Context.ShadowViewCount.Should().Be(0, "rays trace the sun's shadow, so no map is drawn");
        RedAt(still, RightOfMiddle).Should().BeLessThan(RedAt(moved, RightOfMiddle) - 20, "rays meet the posed square before it moves");
        RedAt(moved, HalfLeft).Should().BeLessThan(RedAt(still, HalfLeft) - 20, "posed a unit left, rays meet it there at once");
    }

    [Fact]
    public void MovesAPosedMeshsMotionWithItsPose()
    {
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Motion;
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 1, 1);

        _builder.Scene.Meshes.Pose[row] = Pose(Vector3.Zero, true);
        _builder.Render();
        _builder.Scene.Meshes.Pose[row] = Pose(new Vector3(0.25f, 0, 0), true);
        uint[] moving = _builder.Render();
        _builder.Scene.Meshes.Pose[row] = Pose(new Vector3(0.25f, 0, 0), false);
        uint[] still = _builder.Render();

        int movingRed = RedAt(moving, Middle);
        int stillRed = RedAt(still, Middle);
        Math.Abs(movingRed - 128).Should().BeGreaterThan(30, "the pose moved the floor four pixels since the frame before");
        Math.Abs(stillRed - 128).Should().BeLessThan(4, "the pose held, so nothing moved");
    }

    [Fact]
    public void DrawsInstancedSkinsPosedAsTheyAreDrawnInOneDraw()
    {
        Renderer renderer = _builder.Build();
        int left = PlaceSkinnedFloor(1, Vector3.Zero, 1, 0.25f);
        int right = PlaceSkinnedFloor(1, Vector3.Zero, 1, 0.25f);
        _builder.Scene.Meshes.Id[right] = 2;
        _builder.Scene.Meshes.Flags[left] = MeshFlags.InstancedSkin;
        _builder.Scene.Meshes.Flags[right] = MeshFlags.InstancedSkin;

        SkinPalette skins = _builder.Scene.Skins;
        skins.Begin();
        int leftPose = skins.Reserve(1, false, true, 0);
        int rightPose = skins.Reserve(1, false, true, 0);
        SetMove(skins, leftPose, 0, new Vector3(-4, 0, 0));
        SetMove(skins, rightPose, 0, new Vector3(4, 0, 0));
        _builder.Scene.Meshes.Pose[left] = leftPose;
        _builder.Scene.Meshes.Pose[right] = rightPose;
        uint[] pixels = _builder.Render();

        RedAt(pixels, Middle - 16).Should().BeGreaterThan(60, "the left copy is posed a unit left");
        RedAt(pixels, Middle + 16).Should().BeGreaterThan(60, "the right copy is posed a unit right");
        RedAt(pixels, Middle).Should().BeLessThan(10, "neither stays where both stand");
        renderer.Statistics.InstancedSkins.Should().Be(2);
        renderer.Statistics.Skinned.Should().Be(0, "instanced skins are posed as they are drawn");
        renderer.Statistics.Drawn.Should().Be(1, "both copies of the part are one draw");
    }

    [Fact]
    public void ShadowsWhatAnInstancedSkinHidesFromTheSun()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        int blocker = PlaceSkinnedFloor(2, new Vector3(0, 0.5f, 0), 1, 0.25f);
        _builder.Scene.Meshes.Flags[blocker] = MeshFlags.InstancedSkin;

        _builder.Scene.Meshes.Pose[blocker] = Pose(Vector3.Zero, true);
        uint[] still = _builder.Render();
        _builder.Scene.Meshes.Pose[blocker] = Pose(new Vector3(-4, 0, 0), true);
        uint[] moved = _builder.Render();

        RedAt(still, RightOfMiddle).Should().BeLessThan(RedAt(moved, RightOfMiddle) - 20, "the copy shadows this before it moves");
        RedAt(moved, HalfLeft).Should().BeLessThan(RedAt(still, HalfLeft) - 20, "posed a unit left, its shadow follows it");
    }

    [Fact]
    public void TracesTheShadowOfAnInstancedSkinWhereItStands()
    {
        Renderer renderer = _builder.Build();
        _builder.TraceRays();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        int blocker = PlaceSkinnedFloor(2, new Vector3(0, 0.5f, 0), 1, 0.25f);
        _builder.Scene.Meshes.Flags[blocker] = MeshFlags.InstancedSkin;
        _builder.Scene.Meshes.Pose[blocker] = Pose(Vector3.Zero, true);

        uint[] under = _builder.RenderFrames(4);
        int views = renderer.Context.ShadowViewCount;
        int skins = renderer.Statistics.InstancedSkins;
        Matrix4x4 away = Matrix4x4.CreateScale(0.25f) * Matrix4x4.CreateTranslation(-30, 0.5f, 0);
        _builder.Scene.Meshes.World[blocker] = away;
        uint[] clear = _builder.RenderFrames(4);

        views.Should().Be(0, "rays trace the sun's shadow, so no map draws the copy's");
        skins.Should().Be(1);
        RedAt(under, RightOfMiddle).Should().BeLessThan(RedAt(clear, RightOfMiddle) - 20, "the copy half a unit up hides this from the slanted sun's rays");
    }

    [Fact]
    public void MovesAnInstancedSkinsMotionWithItsPose()
    {
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Motion;
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 1, 1);
        _builder.Scene.Meshes.Flags[row] = MeshFlags.InstancedSkin;

        _builder.Scene.Meshes.Pose[row] = Pose(Vector3.Zero, true);
        _builder.Render();
        _builder.Scene.Meshes.Pose[row] = Pose(new Vector3(0.25f, 0, 0), true);
        uint[] moving = _builder.Render();
        _builder.Scene.Meshes.Pose[row] = Pose(new Vector3(0.25f, 0, 0), false);
        uint[] still = _builder.Render();

        int movingRed = RedAt(moving, Middle);
        int stillRed = RedAt(still, Middle);
        Math.Abs(movingRed - 128).Should().BeGreaterThan(30, "the joints of the frame before put the floor four pixels away");
        Math.Abs(stillRed - 128).Should().BeLessThan(4, "the pose held, so nothing moved");
    }

    [Fact]
    public void DrawsALineRoundAnOutlinedInstancedSkin()
    {
        _builder.Build();
        int row = PlaceSkinnedFloor(1, Vector3.Zero, 1, 1);
        _builder.Scene.Meshes.Flags[row] = MeshFlags.InstancedSkin;
        _builder.Scene.Meshes.Outline[row] = new Vector4(1, 0, 0, 1);

        _builder.Scene.Meshes.Pose[row] = Pose(Vector3.Zero, true);
        uint[] outlined = _builder.Render();

        // The floor spans columns 16 to 47; the line lies just outside it.
        uint line = RendererTestsBuilder.Pixel(outlined, 15, Middle);
        RendererTestsBuilder.Red(line).Should().BeGreaterThan(150, "a red line runs round the posed copy");
        RendererTestsBuilder.Green(line).Should().BeLessThan(40);
    }

    [Fact]
    public void PosesAFrameLikeTheLastWithoutAllocating()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        int row = PlaceSkinnedFloor(2, new Vector3(0, 0.5f, 0), 1, 0.25f);
        int crowd = PlaceSkinnedFloor(3, new Vector3(0.5f, 0.5f, 0), 1, 0.25f);
        _builder.Scene.Meshes.Flags[crowd] = MeshFlags.InstancedSkin;
        _builder.Scene.Meshes.Outline[crowd] = new Vector4(1, 0, 0, 1);
        for (int frame = 0; frame < 4; frame++)
        {
            Vector3 move = new Vector3(frame * 0.1f, 0, 0);
            int pose = Pose(move, true);
            _builder.Scene.Meshes.Pose[row] = pose;
            _builder.Scene.Meshes.Pose[crowd] = pose;
            _builder.Render();
        }

        Vector3 last = new Vector3(0.5f, 0, 0);
        int lastPose = Pose(last, true);
        _builder.Scene.Meshes.Pose[row] = lastPose;
        _builder.Scene.Meshes.Pose[crowd] = lastPose;
        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0, "a posed frame like the last reuses the vertices, joints, copies and work it made");
        renderer.Statistics.Skinned.Should().Be(1);
        renderer.Statistics.InstancedSkins.Should().Be(1);
    }

    /// <summary>
    /// The floor model as one part, every corner moved by joint 0 alone or shared with joint 1, placed at the size given with a
    /// ball wide enough for any pose here.
    /// </summary>
    private int PlaceSkinnedFloor(int id, Vector3 position, int joints, float scale)
    {
        ModelFileWriter model = new ModelFileWriter();
        ModelFileWriter.Part floor = RendererTestsBuilder.AddFloor(model);
        floor.Skin = MakeSkin(4, 0, joints - 1);
        MeshHandle mesh = _builder.LoadModel("Skinned" + id, model);
        int row = _builder.Place(mesh, id, position, scale);
        _builder.Scene.Meshes.BoundsRadius[row] = 4;
        return row;
    }

    /// <summary>Starts the palette's frame with a pose of one joint moving by the step given.</summary>
    private int Pose(Vector3 move, bool changed)
    {
        SkinPalette skins = _builder.Scene.Skins;
        skins.Begin();
        int pose = skins.Reserve(1, false, changed, 0);
        SetMove(skins, pose, 0, move);
        return pose;
    }

    /// <summary>Sets the pose's joint to a move without a turn: the dual quaternion of no rotation and half the move.</summary>
    private static void SetMove(SkinPalette skins, int pose, int joint, Vector3 move)
    {
        Span<Vector4> joints = skins.GetJoints(pose);
        joints[joint * 2] = new Vector4(0, 0, 0, 1);
        joints[(joint * 2) + 1] = new Vector4(move * 0.5f, 0);
    }

    /// <summary>A skin of four weights a vertex: every vertex on the first joint, or half on each when the second differs.</summary>
    private static byte[] MakeSkin(int vertexCount, int first, int second)
    {
        byte[] skin = new byte[vertexCount * 12];
        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            int at = vertex * 12;
            skin[at] = (byte)first;
            skin[at + 2] = (byte)second;
            if (first == second)
            {
                skin[at + 8] = 255;
            }
            else
            {
                skin[at + 8] = 128;
                skin[at + 9] = 127;
            }
        }

        return skin;
    }

    /// <summary>The red of the pixel in the column on the middle row.</summary>
    private static int RedAt(uint[] pixels, int column)
    {
        uint pixel = RendererTestsBuilder.Pixel(pixels, column, Middle);
        return RendererTestsBuilder.Red(pixel);
    }
}
