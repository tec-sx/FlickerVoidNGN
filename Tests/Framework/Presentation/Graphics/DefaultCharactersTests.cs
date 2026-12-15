using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Presentation.Graphics.Tests;

/// <summary>The Framework's default characters, a boxy body on each of its three skeletons, as a game places and draws them.</summary>
public sealed class DefaultCharactersTests : IDisposable
{
    private const string Folder = "Engine/Animation/";

    private const string Characters = Folder + "Characters/";

    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData("Humanoid", 93)]
    [InlineData("Quadruped", 36)]
    [InlineData("Volant", 44)]
    public void EachIsDrawnAsOneSkinnedPartOnItsKindsSkeleton(string kind, int joints)
    {
        Game game = Place(kind);

        Entity character = game.Names.Find(new EntityId(1));
        Mesh? mesh = game.Graphics!.Meshes.GetMesh(character);
        mesh.Should().NotBeNull();
        mesh!.Name.Should().Be(MeshTable.GetBuiltPath(Characters + kind + ".glb"));
        mesh.PartCount.Should().Be(1, "a character is one draw, its colours a palette in one painting");
        game.Animation.Animators.GetModelPose(character).Length.Should().Be(joints);
        RenderScene scene = game.Graphics.GetScene(RenderLayers.World);
        scene.Skins.Count.Should().Be(1);
        _builder.CountWarnings().Should().Be(0);
    }

    [Theory]
    [InlineData("Humanoid")]
    [InlineData("Quadruped")]
    [InlineData("Volant")]
    public void EachStandsOnTheGroundAtItsPlace(string kind)
    {
        Game game = Place(kind);

        Entity character = game.Names.Find(new EntityId(1));
        Mesh mesh = game.Graphics!.Meshes.GetMesh(character)!;
        mesh.Box.Min.Y.Should().BeApproximately(0, 0.001f, "its feet are on its place");
    }

    [Theory]
    [InlineData("Humanoid")]
    [InlineData("Quadruped")]
    [InlineData("Volant")]
    public void EachIsBoundWhereItsSkeletonRests(string kind)
    {
        Game game = Place(kind);

        string skeletonPath = Folder + kind + ".slskeleton";
        Rig rig = game.Animation.Library.FindRig(Characters + kind + ".glb")!;
        Skeleton skeleton = game.Animation.Library.FindSkeleton(skeletonPath)!;
        rig.Skeleton.Should().Be(skeletonPath);
        rig.Names.Should().Equal(skeleton.Names, "every joint of the skeleton is the rig's, in its order");
        ReadOnlySpan<JointTransform> rest = skeleton.ModelRestPose;
        for (int joint = 0; joint < rig.JointCount; joint++)
        {
            JointTransform atRest = JointTransform.Combine(rest[joint], rig.InverseBinds[joint]);
            atRest.Translation.Length().Should().BeLessThan(0.0001f, rig.Names[joint] + " is bound where the skeleton rests");
            float turned = MathF.Abs(Quaternion.Dot(atRest.Rotation, Quaternion.Identity));
            turned.Should().BeApproximately(1, 0.0001f, rig.Names[joint] + " is bound unturned");
        }
    }

    private Game Place(string kind)
    {
        string scene = """
            {
              "entities": [
                { "id": "0000000000000001", "name": "Character", "transform": { "position": [0, 0, 0] },
                  "animator": { "character": "CHARACTER" }, "meshLook": { } }
              ]
            }
            """;
        string character = Characters + kind + ".slcharacter";
        _builder.WithScene("Scenes/Default.slscene", scene.Replace("CHARACTER", character, StringComparison.Ordinal));
        Game game = _builder.Build();
        _builder.Run(2);
        return game;
    }
}
