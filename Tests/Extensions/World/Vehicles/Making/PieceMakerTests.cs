using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Vehicles.Tests.Making;

public class PieceMakerTests
{
    [Fact]
    public void ABoxStandsOnItsPosition()
    {
        VehiclePiece piece = PieceMakerTestsBuilder.Piece(VehiclePieceType.Box);
        piece.Size = new Vector3(1, 2, 3);
        piece.Position = new Vector3(0.5f, 1, 0);

        Solid solid = PieceMakerTestsBuilder.Make(piece);

        Bounds bounds = solid.GetBounds();
        bounds.Min.Should().Be(new Vector3(0, 1, -1.5f));
        bounds.Max.Should().Be(new Vector3(1, 3, 1.5f));
        PieceMakerTestsBuilder.VolumeOf(solid).Should().BeApproximately(6, 1e-3f);
    }

    [Fact]
    public void ACylinderLiesAcross()
    {
        VehiclePiece piece = PieceMakerTestsBuilder.Piece(VehiclePieceType.Cylinder);
        piece.Size = new Vector3(0.3f, 0.2f, 32);

        Solid solid = PieceMakerTestsBuilder.Make(piece);

        solid.GetBounds().Max.X.Should().BeApproximately(0.1f, 1e-5f);
        solid.GetBounds().Max.Y.Should().BeApproximately(0.3f, 2e-3f);
        PieceMakerTestsBuilder.VolumeOf(solid).Should().BeApproximately(MathF.PI * 0.09f * 0.2f, 1e-3f);
    }

    [Fact]
    public void AHoleGoesThroughACylinder()
    {
        VehiclePiece piece = PieceMakerTestsBuilder.Piece(VehiclePieceType.Cylinder);
        piece.Size = new Vector3(0.3f, 0.2f, 32);
        piece.Hole = 0.2f;

        Solid solid = PieceMakerTestsBuilder.Make(piece);

        solid.IsClosed.Should().BeTrue();
        PieceMakerTestsBuilder.VolumeOf(solid).Should().BeApproximately(MathF.PI * (0.09f - 0.04f) * 0.2f, 1e-3f);
        piece.Bevel = 0.03f;
        Solid cut = PieceMakerTestsBuilder.Make(piece);
        PieceMakerTestsBuilder.VolumeOf(cut).Should().BeInRange(0.8f * MathF.PI * 0.05f * 0.2f, 0.98f * MathF.PI * 0.05f * 0.2f);
        PieceMakerTestsBuilder.FlatnessOf(cut).Should().BeLessThan(1e-5f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AProfileOfEitherWayRoundIsSolidAndItsFacesFlat(bool backwards)
    {
        // The side of a car's rear: an arch cut out of it, narrower at the top, leaning in, its edges cut.
        Vector2[] outline = new Vector2[] { new Vector2(-1.8f, 0.2f), new Vector2(-1.5f, 0.2f), new Vector2(-1.4f, 0.5f), new Vector2(-1.2f, 0.6f), new Vector2(-1, 0.5f), new Vector2(-0.9f, 0.2f), new Vector2(-0.5f, 0.2f), new Vector2(-0.5f, 0.9f), new Vector2(-1.7f, 0.9f) };
        if (backwards)
        {
            Array.Reverse(outline);
        }

        VehiclePiece piece = PieceMakerTestsBuilder.Piece(VehiclePieceType.Profile);
        piece.Outline = outline;
        piece.Width = new Vector2(1.6f, 1.4f);
        piece.Lean = 0.1f;
        piece.Bevel = 0.04f;

        Solid solid = PieceMakerTestsBuilder.Make(piece);

        solid.IsClosed.Should().BeTrue();
        PieceMakerTestsBuilder.VolumeOf(solid).Should().BeInRange(0.9f, 1.2f);
        PieceMakerTestsBuilder.FlatnessOf(solid).Should().BeLessThan(1e-5f);
        solid.GetBounds().Min.X.Should().BeApproximately(-0.8f, 0.015f);
    }

    [Fact]
    public void ATwinIsTheSameOnTheOtherSide()
    {
        VehiclePiece piece = PieceMakerTestsBuilder.Piece(VehiclePieceType.Box);
        piece.Size = new Vector3(0.1f, 1, 1);
        piece.Position = new Vector3(0.7f, 0, 0);
        Solid solid = PieceMakerTestsBuilder.Make(piece);

        Solid twin = PieceMaker.MakeTwin(solid);

        twin.GetBounds().Max.X.Should().BeApproximately(-0.65f, 1e-5f);
        PieceMakerTestsBuilder.VolumeOf(twin).Should().BeApproximately(0.1f, 1e-4f, "it is not turned inside out");
    }
}
