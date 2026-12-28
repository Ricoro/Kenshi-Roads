using System.Numerics;

namespace BuildableRoads.Tests;

public class RoadShapeTests
{
    static readonly Vector3[] Corner = [new(0, 0, 0), new(1000, 0, 0), new(1000, 0, 1000)];

    [Fact]
    public void A_straight_road_goes_through_its_points_only() => Assert.Equal(Corner, RoadShape.Line(Corner, curved: false));

    [Fact]
    public void A_curved_road_goes_through_its_points_and_rounds_the_corner()
    {
        var line = RoadShape.Line(Corner, curved: true);

        Assert.All(Corner, p => Assert.Contains(line, l => Vector3.Distance(l, p) < 0.01f));
        for (int i = 1; i + 1 < line.Count; i++)
        {
            var (before, after) = (Vector3.Normalize(line[i] - line[i - 1]), Vector3.Normalize(line[i + 1] - line[i]));
            Assert.True(Vector3.Dot(before, after) > 0.8f, $"a sharp turn at {line[i]}");
        }
    }

    [Fact]
    public void Two_points_are_a_straight_line_either_way() => Assert.Equal(Corner[..2], RoadShape.Line(Corner[..2], curved: true));

    [Fact]
    public void Points_on_one_spot_do_not_break_a_curve() =>
        Assert.All(RoadShape.Line([Vector3.Zero, Vector3.Zero, new(100, 0, 0)], curved: true), p => Assert.True(float.IsFinite(p.X)));

    [Fact]
    public void Distance_is_to_the_nearest_piece()
    {
        Assert.Equal(50, RoadShape.Distance(Corner, 500, 50), 3);
        Assert.Equal(100, RoadShape.Distance(Corner, -100, 0), 3);
        Assert.Equal(30, RoadShape.Distance(Corner, 1030, 700), 3);
    }
}
