using System.Numerics;
using Meitou.Simulation;

namespace BuildableRoads;

/// <summary>How a road runs from point to point. Locked goes dead straight on or turns a right angle, however rough the clicks are.</summary>
public enum RoadForm { Straight, Curved, Locked }

/// <summary>What the player is doing with roads right now: the choices of the panel and the points placed so far. Knows nothing of the screen.</summary>
public sealed class RoadTool
{
    /// <summary>A click this near a road's edge still means the road.</summary>
    const float ClickReach = 2 * RoadRules.UnitsPerMetre;

    readonly List<Vector3> _points = [];

    public bool On { get; private set; }
    public bool Removing { get; private set; }
    public RoadKind Kind { get; set; } = RoadKind.Street;
    public RoadForm Form { get; set; }
    public bool Curved => Form == RoadForm.Curved;
    public IReadOnlyList<Vector3> Points => _points;
    public bool CanBuild => _points.Count >= 2;

    public void Open() => On = true;

    public void Close()
    {
        On = Removing = false;
        _points.Clear();
    }

    /// <summary>Switches between drawing and removing. Points already placed stay for when drawing goes on.</summary>
    public void Remove(bool removing) => Removing = removing;

    /// <summary>Takes back the last point.</summary>
    public void Undo()
    {
        if (_points.Count > 0) _points.RemoveAt(_points.Count - 1);
    }

    /// <summary>Esc: stops removing, else drops the points, else closes.</summary>
    public void Cancel()
    {
        if (Removing) Removing = false;
        else if (_points.Count > 0) _points.Clear();
        else Close();
    }

    /// <summary>The order that builds the road through the points, which are then gone; null with fewer than two.</summary>
    public SimCommand? Build(long tick)
    {
        if (!CanBuild) return null;

        Vector3[] points = [.. _points];
        _points.Clear();
        return new BuildRoad(Kind, Curved, points) { Tick = tick };
    }

    /// <summary>A right click on the ground: places a point, or takes away the road there. What the player should be told, or the order to give.</summary>
    public (string? Problem, SimCommand? Order) Click(Vector3 at, WorldSnapshot snapshot)
    {
        if (snapshot.Extra<RoadsView>() is not { } view) return (NotHere, null);

        if (Removing)
            return RoadAt(at, view, snapshot.Viewer.FactionId) is { } road ? (null, new RemoveRoad(road.Id) { Tick = snapshot.Tick }) : ("There is no road of yours here", null);

        at = Lock(at, view, snapshot.Viewer.FactionId);
        if (!Allowed(at, snapshot)) return ("Roads can only be built in and around your own outposts", null);
        if (_points.Count >= RoadRules.MostPoints) return ("This road has enough points: build it and start another from its end", null);

        if (_points.Count == 0 || Vector3.Distance(_points[^1], at) >= RoadRules.NearestPoints) _points.Add(at);
        return (null, null);
    }

    /// <summary>
    /// Where a click at a point places the next one. With <see cref="RoadForm.Locked"/> a road that starts on another begins on its middle line and
    /// runs along or square to it; from the second piece on it goes straight ahead or square to the last piece. Else the point itself.
    /// </summary>
    public Vector3 Lock(Vector3 at, RoadsView? view, string owner)
    {
        if (Form != RoadForm.Locked) return at;

        var from = _points.Count > 0 ? _points[^1] : at;
        bool first = _points.Count < 2;
        (Vector3 Middle, Vector2 Along)? road = first && view is not null && RoadAt(from, view, owner) is { } on ? RoadShape.Nearest(on.Line, from.X, from.Z) : null;
        if (_points.Count == 0) return road is { } start ? start.Middle with { Y = at.Y } : at;

        var along = first ? road?.Along ?? Vector2.Zero : Vector2.Normalize(new Vector2(from.X - _points[^2].X, from.Z - _points[^2].Z));
        if (along == Vector2.Zero) return at;   // nothing to line up with: the first piece sets the direction

        var way = new Vector2(at.X - from.X, at.Z - from.Z);
        var side = new Vector2(-along.Y, along.X);
        float ahead = Vector2.Dot(way, along), across = Vector2.Dot(way, side);
        // Back is only a way to go for the first piece: a later one would run over the road itself.
        var move = (first ? MathF.Abs(ahead) : ahead) >= MathF.Abs(across) ? along * ahead : side * across;
        return new Vector3(from.X + move.X, at.Y, from.Z + move.Y);
    }

    public const string NotHere = "Roads can only be built by the host of the game";

    /// <summary>Whether the viewer may build a road at a point.</summary>
    public static bool Allowed(Vector3 at, WorldSnapshot snapshot) =>
        RoadRules.Near(at, snapshot.Outposts.Where(o => o.Owner == snapshot.Viewer.Faction).Select(o => (o.Position, o.Radius)));

    /// <summary>The viewer's road at a point: the last built where two cross.</summary>
    public static Road? RoadAt(Vector3 at, RoadsView view, string owner) =>
        view.Roads.LastOrDefault(r => r.Owner == owner && RoadShape.Distance(r.Line, at.X, at.Z) <= r.Half + ClickReach);
}
