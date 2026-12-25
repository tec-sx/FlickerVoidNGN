using System.Numerics;
using System.Text;
using System.Text.Json;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Framework.Graphics.Tests.Solids;

public sealed class SolidJsonTests
{
    /// <summary>A box with its top face left out, so the edges round the top meet one face each.</summary>
    private const string OpenBox = """
        {
          "points": [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0], [0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]],
          "faces": [[0, 3, 2, 1], [4, 5, 6, 7], [0, 4, 7, 3], [1, 2, 6, 5], [0, 1, 5, 4]]
        }
        """;

    [Fact]
    public void WritesPointsAndFacesAndReadsThemBack()
    {
        Solid box = Solid.Box(new Vector3(2, 1, 3));

        string json = Write(box);
        using JsonDocument document = JsonDocument.Parse(json);
        bool read = SolidJson.TryRead(document.RootElement, out Solid? back, out string problem);

        json.Should().StartWith("{\"points\":[[-1,0,-1.5],").And.Contain("],\"faces\":[[5,1,3,7],");
        read.Should().BeTrue(problem);
        back!.Points.ToArray().Should().Equal(box.Points.ToArray());
        back.Corners.ToArray().Should().Equal(box.Corners.ToArray());
        back.FaceCount.Should().Be(6);
    }

    [Fact]
    public void ReadsAnOpenSolidAsTheMeshToolsLeaveIt()
    {
        using JsonDocument document = JsonDocument.Parse(OpenBox);

        bool read = SolidJson.TryRead(document.RootElement, out Solid? solid, out string problem);

        read.Should().BeTrue(problem);
        solid!.IsClosed.Should().BeFalse();
        solid.FaceCount.Should().Be(5);
    }

    [Theory]
    [InlineData("""{ "points": [[0, 0, 0]] }""", "A solid needs its points and faces*")]
    [InlineData("""{ "points": [[0, 0]], "faces": [] }""", "The solid's point 0 is not three numbers*")]
    [InlineData("""{ "points": [[0, 0, 0]], "faces": [[0, "one", 2]] }""", "*by something other than its number*")]
    public void RefusesWhatIsNotASolid(string json, string message)
    {
        using JsonDocument document = JsonDocument.Parse(json);

        bool read = SolidJson.TryRead(document.RootElement, out Solid? _, out string problem);

        read.Should().BeFalse();
        problem.Should().Match(message);
    }

    private static string Write(Solid solid)
    {
        System.IO.MemoryStream stream = new System.IO.MemoryStream();
        Utf8JsonWriter writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        SolidJson.Write(writer, solid);
        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
