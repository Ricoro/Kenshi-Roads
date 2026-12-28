using System.Numerics;

namespace BuildableRoads;

/// <summary>The line of a road through its points, on the ground plane.</summary>
public static class RoadShape
{
    /// <summary>Pieces a curved stretch between two points is drawn with.</summary>
    const int Steps = 12;

    /// <summary>The middle line: the points themselves, or a curve through them that never overshoots (centripetal Catmull-Rom).</summary>
    public static IReadOnlyList<Vector3> Line(IReadOnlyList<Vector3> points, bool curved)
    {
        if (!curved || points.Count < 3) return points;

        var line = new List<Vector3> { points[0] };
        for (int i = 0; i + 1 < points.Count; i++)
        {
            Vector3 b = points[i], c = points[i + 1];
            Vector3 a = i > 0 ? points[i - 1] : 2 * b - c, d = i + 2 < points.Count ? points[i + 2] : 2 * c - b;
            for (int step = 1; step < Steps; step++) line.Add(Curve(a, b, c, d, step / (float)Steps));
            line.Add(c);
        }

        return line;
    }

    static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float share)
    {
        float t1 = Knot(a, b), t2 = t1 + Knot(b, c), t3 = t2 + Knot(c, d), t = t1 + (t2 - t1) * share;
        var ab = Vector3.Lerp(a, b, t / t1);
        var bc = Vector3.Lerp(b, c, (t - t1) / (t2 - t1));
        var cd = Vector3.Lerp(c, d, (t - t2) / (t3 - t2));
        return Vector3.Lerp(Vector3.Lerp(ab, bc, t / t2), Vector3.Lerp(bc, cd, (t - t1) / (t3 - t1)), (t - t1) / (t2 - t1));
    }

    static float Knot(Vector3 from, Vector3 to) => MathF.Max(MathF.Sqrt(Vector3.Distance(from, to)), 0.01f);

    /// <summary>How far (X/Z) a point is from the line.</summary>
    public static float Distance(IReadOnlyList<Vector3> line, float x, float z)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < line.Count; i++) best = MathF.Min(best, Distance(line[i], line[i + 1], x, z));
        return best;
    }

    /// <summary>How far (X/Z) a point is from one straight piece.</summary>
    public static float Distance(Vector3 from, Vector3 to, float x, float z)
    {
        var start = new Vector2(from.X, from.Z);
        var along = new Vector2(to.X, to.Z) - start;
        var point = new Vector2(x, z) - start;
        float length = along.LengthSquared();
        float share = length > 0 ? Math.Clamp(Vector2.Dot(point, along) / length, 0, 1) : 0;
        return Vector2.Distance(point, along * share);
    }

    /// <summary>The point of the line nearest (X/Z) to another, and which way the line runs there.</summary>
    public static (Vector3 Middle, Vector2 Along) Nearest(IReadOnlyList<Vector3> line, float x, float z)
    {
        var (best, middle, way) = (float.MaxValue, line[0], Vector2.Zero);
        for (int i = 0; i + 1 < line.Count; i++)
        {
            var along = new Vector2(line[i + 1].X - line[i].X, line[i + 1].Z - line[i].Z);
            float distance = Distance(line[i], line[i + 1], x, z), length = along.Length();
            if (distance >= best || length < 0.01f) continue;

            float share = Math.Clamp(Vector2.Dot(new Vector2(x - line[i].X, z - line[i].Z), along) / (length * length), 0, 1);
            (best, middle, way) = (distance, Vector3.Lerp(line[i], line[i + 1], share), along / length);
        }

        return (middle, way);
    }
}
