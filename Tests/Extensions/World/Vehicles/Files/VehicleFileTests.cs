using System.Numerics;
using System.Text.Json.Nodes;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Tests.Files;

public class VehicleFileTests
{
    private readonly VehicleFileTestsBuilder _builder = new VehicleFileTestsBuilder();

    [Theory]
    [InlineData("SmallCar")]
    [InlineData("Van")]
    [InlineData("Truck")]
    [InlineData("Motorcycle")]
    [InlineData("Trailer")]
    public void EveryPresetReadsWithoutAWordAndWritesBackTheSame(string name)
    {
        string json = VehicleFileTestsBuilder.ReadPreset(name);

        VehicleFile? file = _builder.Read(json);

        _builder.Problems.Should().BeEmpty();
        file.Should().NotBeNull();
        string written = VehicleFileTestsBuilder.Write(file!);
        VehicleFile? again = _builder.Read(written);
        _builder.Problems.Should().BeEmpty();
        VehicleFileTestsBuilder.Write(again!).Should().Be(written);
        file!.Parts.Length.Should().Be(again!.Parts.Length);
        JsonNode first = JsonNode.Parse(json)!;
        JsonNode second = JsonNode.Parse(written)!;
        foreach (KeyValuePair<string, JsonNode?> property in first.AsObject())
        {
            second.AsObject().ContainsKey(property.Key).Should().BeTrue(property.Key + " is written back");
        }
    }

    [Fact]
    public void AWrongValueIsToldAndTheRestStands()
    {
        string json = VehicleFileTestsBuilder.Box.Replace("\"mass\": 1000", "\"mass\": \"heavy\"").Replace("\"torque\": 190", "\"torque\": -5");

        VehicleFile? file = _builder.Read(json);

        file.Should().NotBeNull();
        file!.Mass.Should().Be(1000);
        file.Drive.Torque.Should().Be(0);
        _builder.Problems.Should().HaveCount(2);
        _builder.Problems.Should().Contain(p => p.Contains("mass")).And.Contain(p => p.Contains("torque"));
    }

    [Fact]
    public void AFieldNothingReadsIsTold()
    {
        VehicleFile? file = _builder.Read(VehicleFileTestsBuilder.Box.Replace("\"torque\": 190", "\"torque\": 190, \"colour\": 3"));

        file.Should().NotBeNull();
        _builder.Problems.Should().ContainSingle().Which.Should().Contain("colour");
    }

    [Theory]
    [InlineData("\"hull\"", "\"skull\"", "no hull")]
    [InlineData("\"axles\"", "\"axes\"", "no axles")]
    [InlineData("\"torque\": 190", "\"lean\": 45", "leans")]
    public void WhatCannotStandMakesNoVehicle(string from, string to, string told)
    {
        VehicleFile? file = _builder.Read(VehicleFileTestsBuilder.Box.Replace(from, to));

        file.Should().BeNull();
        _builder.Problems.Should().Contain(p => p.Contains(told));
    }

    [Theory]
    [InlineData("{ \"box\": [1, 1] }")]
    [InlineData("{ \"box\": [1, 1, 400] }")]
    [InlineData("{ \"cylinder\": [0.3, 0.2, 2] }")]
    [InlineData("{ \"profile\": [[0, 0], [1, 0]], \"width\": 1 }")]
    [InlineData("{ \"profile\": [[0, 0], [1, 0], [2, 0]], \"width\": 1 }")]
    [InlineData("{ \"ball\": 1 }")]
    [InlineData("7")]
    public void APieceOfNoShapeIsLeftOut(string piece)
    {
        string json = VehicleFileTestsBuilder.Box.Replace("\"pieces\": [ ", "\"pieces\": [ " + piece + ", ");

        VehicleFile? file = _builder.Read(json);

        file!.Parts[0].Pieces.Should().ContainSingle();
        _builder.Problems.Should().NotBeEmpty();
    }

    [Fact]
    public void ASeatTakesAPlaceToStandBesideItAndNoDoorThatIsNone()
    {
        string json = VehicleFileTestsBuilder.Box.Replace("\"sit\": [0.4, 0.5, 0]", "\"sit\": [-0.4, 0.5, 0.2], \"door\": \"body\"");

        VehicleFile? file = _builder.Read(json);

        VehicleSeat seat = file!.Seats[0];
        seat.Stand.X.Should().BeLessThan(-1.2f, "it stands on the seat's own side, outside the hull");
        seat.Stand.Z.Should().Be(0.2f);
        seat.Door.Should().BeEmpty();
        seat.Parameter.Should().Be("Sitting");
        _builder.Problems.Should().ContainSingle().Which.Should().Contain("door");
    }

    [Fact]
    public void OneSeatDrives()
    {
        string json = VehicleFileTestsBuilder.Box.Replace("\"seats\": [ ", "\"seats\": [ { \"id\": \"First\", \"drives\": true, \"sit\": [0, 0.5, 0] }, ");

        VehicleFile? file = _builder.Read(json);

        file!.FindDrivingSeat().Should().Be(0);
        file.Seats[1].Drives.Should().BeFalse();
        _builder.Problems.Should().ContainSingle().Which.Should().Contain("drives");
    }

    [Fact]
    public void AMovesAxisIsMadeOneLong()
    {
        string json = VehicleFileTestsBuilder.Box.Replace("{ \"id\": \"body\",", "{ \"id\": \"body\", \"moves\": { \"by\": \"steer\", \"axis\": [0, 3, 4] },");

        VehicleFile? file = _builder.Read(json);

        file!.Parts[0].Move.Type.Should().Be(VehicleMoveType.Steer);
        Vector3.Distance(file.Parts[0].Move.Axis, new Vector3(0, 0.6f, 0.8f)).Should().BeLessThan(1e-5f);
    }
}
