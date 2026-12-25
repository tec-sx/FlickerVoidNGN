using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Framework.Graphics.Tests.Solids;

public sealed class SolidTrianglesTests
{
    private readonly SolidTriangles _triangles = new SolidTriangles();

    [Fact]
    public void ABoxMakesTwelveTrianglesWithFlatNormalsAndTextureCoordinatesInMetres()
    {
        Solid box = Solid.Box(new Vector3(2, 1, 3));

        _triangles.Write(box);

        _triangles.IndexCount.Should().Be(36);
        _triangles.VertexCount.Should().Be(24);
        _triangles.BodyIndexCount.Should().Be(36);
        int frontTopLeft = FindVertex(new Vector3(-1, 1, 1.5f), Vector3.UnitZ);
        int frontBottomRight = FindVertex(new Vector3(1, 0, 1.5f), Vector3.UnitZ);
        _triangles.Attributes[frontTopLeft].Uv.Should().Be(Vector2.Zero);
        _triangles.Attributes[frontBottomRight].Uv.Should().Be(new Vector2(2, 1));
        Vector2 topSpan = Vector2.Zero;
        for (int i = 0; i < _triangles.VertexCount; i++)
        {
            if (_triangles.Attributes[i].Normal == Vector3.UnitY)
            {
                topSpan = Vector2.Max(topSpan, _triangles.Attributes[i].Uv);
            }
        }

        topSpan.Should().Be(new Vector2(2, 3));
    }

    [Fact]
    public void ASharedTextureRunsOnFromOneSolidToTheNext()
    {
        Solid below = Solid.Box(new Vector3(2, 1, 3));
        Solid above = below.Transform(Matrix4x4.CreateTranslation(0, 1, 0));

        _triangles.Write(below, true, null);
        Vector2 end = _triangles.Attributes[FindVertex(new Vector3(-1, 1, 1.5f), Vector3.UnitZ)].Uv;
        _triangles.Write(above, true, null);
        Vector2 start = _triangles.Attributes[FindVertex(new Vector3(-1, 1, 1.5f), Vector3.UnitZ)].Uv;

        start.Should().Be(end);
        end.Should().Be(new Vector2(-1, -1));
    }

    [Fact]
    public void DrawnTrianglesAreWoundClockwiseFromOutsideAndBodyTrianglesCounterClockwise()
    {
        Solid box = Solid.Box(new Vector3(2, 1, 3));
        Solid cylinder = Solid.Cylinder(0.4f, 0.3f, 12);

        _triangles.Write(box);
        bool boxDrawn = AllDrawnClockwise();
        bool boxBody = AllBodyCounterClockwise(box, new Vector3(0, 0.5f, 0));
        _triangles.Write(cylinder);
        bool cylinderDrawn = AllDrawnClockwise();
        bool cylinderBody = AllBodyCounterClockwise(cylinder, new Vector3(0, 0.15f, 0));

        boxDrawn.Should().BeTrue();
        boxBody.Should().BeTrue();
        cylinderDrawn.Should().BeTrue();
        cylinderBody.Should().BeTrue();
        _triangles.IndexCount.Should().Be(3 * ((12 * 2) + (2 * 10)));
    }

    [Fact]
    public void AFaceThatBendsInwardIsCutIntoEarsThatFillOnlyItself()
    {
        Solid ell = SolidTrianglesTestsBuilder.MakeEll();

        _triangles.Write(ell);

        float top = 0;
        int topTriangles = 0;
        for (int i = 0; i < _triangles.IndexCount; i += 3)
        {
            uint a = _triangles.Indices[i];
            if (_triangles.Attributes[a].Normal != Vector3.UnitY)
            {
                continue;
            }

            Vector3 pa = _triangles.Positions[a];
            Vector3 pb = _triangles.Positions[_triangles.Indices[i + 1]];
            Vector3 pc = _triangles.Positions[_triangles.Indices[i + 2]];
            Vector3 turn = Vector3.Cross(pb - pa, pc - pa);
            top += turn.Length() / 2;
            topTriangles++;
        }

        topTriangles.Should().Be(4);
        top.Should().BeApproximately(3, 1e-4f, "the L of a 2 m square less a 1 m one");
        AllDrawnClockwise().Should().BeTrue();
    }

    [Fact]
    public void GivesTheTrianglesAsOnePartOfAMesh()
    {
        Solid box = Solid.Box(Vector3.One);
        _triangles.Write(box);

        MeshData data = _triangles.ToMeshData();

        data.Positions.Length.Should().Be(24);
        data.Attributes.Length.Should().Be(24);
        data.Indices.Length.Should().Be(36);
        data.Parts.Length.Should().Be(1);
        data.Parts[0].IndexCount.Should().Be(36);
        data.Parts[0].VertexCount.Should().Be(24);
    }

    [Fact]
    public void WritingAnotherSolidReplacesWhatWasThere()
    {
        Solid cylinder = Solid.Cylinder(1, 1, 32);
        Solid box = Solid.Box(Vector3.One);
        _triangles.Write(cylinder);

        _triangles.Write(box);

        _triangles.VertexCount.Should().Be(24);
        _triangles.IndexCount.Should().Be(36);
        _triangles.BodyIndexCount.Should().Be(36);
    }

    private int FindVertex(Vector3 position, Vector3 normal)
    {
        for (int i = 0; i < _triangles.VertexCount; i++)
        {
            if (_triangles.Positions[i] == position && _triangles.Attributes[i].Normal == normal)
            {
                return i;
            }
        }

        return -1;
    }

    // Seen from the side its normal points to, each triangle turns clockwise.
    private bool AllDrawnClockwise()
    {
        for (int i = 0; i < _triangles.IndexCount; i += 3)
        {
            uint a = _triangles.Indices[i];
            Vector3 pa = _triangles.Positions[a];
            Vector3 pb = _triangles.Positions[_triangles.Indices[i + 1]];
            Vector3 pc = _triangles.Positions[_triangles.Indices[i + 2]];
            Vector3 turn = Vector3.Cross(pb - pa, pc - pa);
            if (Vector3.Dot(turn, _triangles.Attributes[a].Normal) >= 0)
            {
                return false;
            }
        }

        return true;
    }

    // Each body triangle of a convex solid turns counter-clockwise seen from outside, away from the middle.
    private bool AllBodyCounterClockwise(Solid solid, Vector3 middle)
    {
        for (int i = 0; i < _triangles.BodyIndexCount; i += 3)
        {
            Vector3 pa = solid.GetPoint(_triangles.BodyIndices[i]);
            Vector3 pb = solid.GetPoint(_triangles.BodyIndices[i + 1]);
            Vector3 pc = solid.GetPoint(_triangles.BodyIndices[i + 2]);
            Vector3 turn = Vector3.Cross(pb - pa, pc - pa);
            if (Vector3.Dot(turn, pa - middle) <= 0)
            {
                return false;
            }
        }

        return true;
    }

    [Fact]
    public void FillsAFaceThatCrossesItselfInOnePass()
    {
        const int Corners = 1024;
        Solid crossed = SolidTrianglesTestsBuilder.MakeCrossed(Corners);

        _triangles.Write(crossed);

        _triangles.IndexCount.Should().Be((Corners - 2) * 3);
    }
}
