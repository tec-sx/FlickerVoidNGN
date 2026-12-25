using System.Numerics;

namespace Straylight.Extensions.Water.Bodies.Tests;

public sealed class RiverCourseTests
{
    [Fact]
    public void WaterNeverClimbsWhateverItsPointsSay()
    {
        RiverCourse course = Make(Point(0, 5, 0), Point(3, 5.4f, 10), Point(0, 4, 20), Point(2, 4.2f, 30));

        for (int i = 1; i < course.Count; i++)
        {
            course.Middles[i].Y.Should().BeLessThanOrEqualTo(course.Middles[i - 1].Y);
        }
    }

    [Fact]
    public void ItsSectionsLieEvenlyAlongIt()
    {
        RiverCourse course = Make(Point(0, 1, 0), Point(8, 1, 6), Point(0, 1, 14), Point(9, 1, 30));

        for (int i = 1; i < course.Count; i++)
        {
            float apart = Vector3.Distance(course.Middles[i - 1], course.Middles[i]);
            apart.Should().BeApproximately(course.Step, course.Step * 0.1f);
        }
    }

    [Fact]
    public void APlaceIsFoundWhereItWasPut()
    {
        RiverCourse course = Make(Point(0, 1, 0), Point(8, 1, 12), Point(0, 1, 24), Point(9, 1, 40));

        for (int section = 1; section < course.Count - 1; section += 7)
        {
            Vector3 place = course.GetPlace(section, 0.6f);
            course.Find(place.X, place.Z, out float found, out float across).Should().BeTrue();

            found.Should().BeApproximately(section, 1);
            across.Should().BeApproximately(course.HalfWidths[section] * 0.6f, 0.15f);
        }
    }

    [Fact]
    public void AFallHurriesTheWaterDown()
    {
        RiverCourse course = Make(Point(0, 5, 0), Point(0, 5, 10), Point(0, 2, 11), Point(0, 2, 20));

        float fastest = 0;
        for (int i = 0; i < course.Count; i++)
        {
            fastest = MathF.Max(fastest, course.Speeds[i]);
        }

        fastest.Should().BeGreaterThan(course.Speeds[1] * 2);
    }

    private static RiverPoint Point(float x, float y, float z)
    {
        return Water.Tests.WaterTableTestsBuilder.Point(x, y, z);
    }

    private static RiverCourse Make(params RiverPoint[] points)
    {
        Matrix4x4 place = Matrix4x4.Identity;
        return new RiverCourse(points, in place);
    }
}
