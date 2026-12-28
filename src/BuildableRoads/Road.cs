using System.Numerics;

namespace BuildableRoads;

/// <summary>What a road is for, which sets its width. The numbers go into saves.</summary>
public enum RoadKind : byte { Path = 0, Street = 1, Main = 2 }

/// <summary>A square of ground a road leaves out, so the ore rock in it stays: its middle and half its side.</summary>
public readonly record struct Gap(float X, float Z, float Half);

/// <summary>A road as it was built.</summary>
/// <param name="Owner">The string id of the faction that built it.</param>
public sealed record Road(int Id, string Owner, RoadKind Kind, bool Curved, IReadOnlyList<Vector3> Points, IReadOnlyList<Gap> Gaps)
{
    /// <summary>The middle line, as <see cref="RoadShape.Line"/> draws it.</summary>
    public IReadOnlyList<Vector3> Line => field ??= RoadShape.Line(Points, Curved);

    public float Half => Kind.Width() / 2;
}

/// <summary>The rules of where and how a road may be built.</summary>
public static class RoadRules
{
    public const float UnitsPerMetre = 10;
    /// <summary>How far past an own outpost's radius a road may go.</summary>
    public const float Reach = 100 * UnitsPerMetre;
    public const int MostPoints = 64, MostRoads = 1000;
    /// <summary>Two points nearer than this are one.</summary>
    public const float NearestPoints = 1 * UnitsPerMetre;

    public static float Width(this RoadKind kind) => kind switch
    {
        RoadKind.Path => 5 * UnitsPerMetre,
        RoadKind.Street => 7 * UnitsPerMetre,
        _ => 10 * UnitsPerMetre,
    };

    /// <summary>Whether <paramref name="point"/> is in or just outside one of the <paramref name="outposts"/>.</summary>
    public static bool Near(Vector3 point, IEnumerable<(Vector3 At, float Radius)> outposts)
    {
        foreach (var (at, radius) in outposts)
        {
            float reach = radius + Reach;
            if (Vector2.DistanceSquared(new(at.X, at.Z), new(point.X, point.Z)) <= reach * reach) return true;
        }

        return false;
    }
}
