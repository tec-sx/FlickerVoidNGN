using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Paint;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Tests.Paint;

public sealed class MeshShapeTests
{
    private static readonly bool[] OneSided = new bool[] { false };

    [Fact]
    public void ARayMeetsAFrontAndPassesThroughABack()
    {
        MeshShape wall = MeshShapeTestsBuilder.BuildWall();

        float fromFront = 100;
        float fromBack = 100;
        float fromBackOfTwoSided = 100;
        SurfaceRay ahead = Look(new Vector3(0.5f, 0.25f, 3), -Vector3.UnitZ);
        SurfaceRay behind = Look(new Vector3(0.5f, 0.25f, -3), Vector3.UnitZ);

        wall.FindHit(in ahead, OneSided, ref fromFront).Should().BeGreaterThanOrEqualTo(0);
        wall.FindHit(in behind, OneSided, ref fromBack).Should().Be(-1);
        wall.FindHit(in behind, new bool[] { true }, ref fromBackOfTwoSided).Should().BeGreaterThanOrEqualTo(0);

        fromFront.Should().BeApproximately(3, 1e-5f);
        fromBack.Should().Be(100);
        fromBackOfTwoSided.Should().BeApproximately(3, 1e-5f);
    }

    [Fact]
    public void AMeshInAMirrorHasItsFrontsOnTheOtherSide()
    {
        MeshShape wall = MeshShapeTestsBuilder.BuildWall();
        SurfaceRay ahead = Look(new Vector3(0.5f, 0.25f, 3), -Vector3.UnitZ);
        SurfaceRay behind = Look(new Vector3(0.5f, 0.25f, -3), Vector3.UnitZ);
        ahead.IsMirrored = true;
        behind.IsMirrored = true;
        float distance = 100;

        wall.FindHit(in ahead, OneSided, ref distance).Should().Be(-1);
        wall.FindHit(in behind, OneSided, ref distance).Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public void WhatTheCutawayHidesIsPassedThrough()
    {
        // Two walls, one a metre behind the other.
        MeshShape walls = MeshShapeTestsBuilder.Build(new Vector3[]
        {
            new Vector3(-1, -1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0),
            new Vector3(-1, -1, -1), new Vector3(1, 1, -1), new Vector3(1, -1, -1),
        });
        SurfaceRay ray = Look(new Vector3(0.5f, 0, 3), -Vector3.UnitZ);
        SurfaceRay beforeRoom = ray;
        beforeRoom.RoomFrom = 3.5f;
        SurfaceRay overStorey = ray;
        overStorey.HouseFrom = 2;
        overStorey.HouseTo = 3.5f;
        float all = 100;
        float room = 100;
        float house = 100;

        walls.FindHit(in ray, OneSided, ref all).Should().Be(0);
        walls.FindHit(in beforeRoom, OneSided, ref room).Should().Be(3);
        walls.FindHit(in overStorey, OneSided, ref house).Should().Be(3);

        all.Should().BeApproximately(3, 1e-5f);
        room.Should().BeApproximately(4, 1e-5f);
        house.Should().BeApproximately(4, 1e-5f);
    }

    [Fact]
    public void FindsTheNearestOfManyTriangles()
    {
        MeshShape hills = MeshShapeTestsBuilder.BuildHills(40);
        Random random = new Random(7);
        int met = 0;
        for (int i = 0; i < 300; i++)
        {
            Vector3 origin = new Vector3((random.NextSingle() * 60) - 10, 12, (random.NextSingle() * 60) - 10);
            Vector3 aim = new Vector3(random.NextSingle() * 40, 0, random.NextSingle() * 40);
            SurfaceRay ray = Look(origin, Vector3.Normalize(aim - origin));
            float distance = 1000;
            int triangle = hills.FindHit(in ray, OneSided, ref distance);

            float expected = 1000;
            for (int other = 0; other < hills.Mesh.Indices.Length; other += 3)
            {
                float away;
                Vector3 a = hills.GetCorner(other);
                Vector3 b = hills.GetCorner(other + 1);
                Vector3 c = hills.GetCorner(other + 2);
                bool isFront = Vector3.Dot(Vector3.Cross(b - a, c - a), ray.Ray.Direction) > 0;
                if (isFront && ray.Ray.IntersectTriangle(a, b, c, out away) && away < expected)
                {
                    expected = away;
                }
            }

            distance.Should().BeApproximately(expected, 1e-3f);
            (triangle >= 0).Should().Be(expected < 1000);
            met += triangle >= 0 ? 1 : 0;
        }

        met.Should().BeGreaterThan(200);
    }

    [Fact]
    public void ItsNormalRunsFromCornerToCorner()
    {
        Vector3[] corners = new Vector3[] { new Vector3(0, 0, 0), new Vector3(0, 0, 2), new Vector3(2, 0, 0) };
        VertexAttributes[] attributes = new VertexAttributes[]
        {
            new VertexAttributes(Vector3.UnitY, default), new VertexAttributes(Vector3.UnitZ, default), new VertexAttributes(Vector3.UnitX, default),
        };
        MeshCopy mesh = new MeshCopy(corners, attributes, new uint[] { 0, 1, 2 }, new int[] { 0 }, new int[] { 0, 3 }, 1);
        MeshShape shape = new MeshShape(mesh);

        shape.GetNormal(0, new Vector3(0, 0, 2)).Should().Be(Vector3.UnitZ);
        shape.GetNormal(0, new Vector3(1, 0, 0)).Should().Be(new Vector3(0.5f, 0.5f, 0));
        shape.GetNormal(0, new Vector3(0.5f, 0, 0.5f)).Should().Be(new Vector3(0.25f, 0.5f, 0.25f));
    }

    [Fact]
    public void CollectsWhatMayTouchABoxAndNoMore()
    {
        MeshShape hills = MeshShapeTestsBuilder.BuildHills(40);
        List<int> near = new List<int>();

        Bounds box = new Bounds(new Vector3(10.2f, -5, 10.2f), new Vector3(10.8f, 5, 11.8f));

        hills.CollectNear(in box, near);

        near.Count.Should().BeInRange(4, 12, "it stands over two cells of two triangles each, and may touch those beside");
        near.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void TellsWhichTrianglesTheEyeSees()
    {
        MeshShape wall = MeshShapeTestsBuilder.BuildWall();
        Bounds box = new Bounds(new Vector3(-2), new Vector3(2));
        List<int> triangles = new List<int>();

        wall.CollectNear(in box, triangles);

        triangles.Should().HaveCount(2, "they are there from either side");
        foreach (int triangle in triangles)
        {
            wall.IsSeen(triangle, new Vector4(0, 0, 5, 1), false, OneSided).Should().BeTrue();
            wall.IsSeen(triangle, new Vector4(0, 0, 1, 0), false, OneSided).Should().BeTrue("from there a far eye looks too");
            wall.IsSeen(triangle, new Vector4(0, 0, -5, 1), false, OneSided).Should().BeFalse("one looks at its back");
            wall.IsSeen(triangle, new Vector4(0, 0, 5, 1), true, OneSided).Should().BeFalse("its fronts are wound the other way");
            wall.IsSeen(triangle, new Vector4(0, 0, -5, 1), false, new bool[] { true }).Should().BeTrue("it is drawn from both sides");
        }
    }

    private static SurfaceRay Look(Vector3 from, Vector3 way)
    {
        SurfaceRay ray = new SurfaceRay();
        ray.Ray = new Ray(from, way);
        ray.HideNothing();
        return ray;
    }
}
