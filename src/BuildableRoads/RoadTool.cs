using System.Numerics;
using Meitou.Simulation;

namespace BuildableRoads;

/// <summary>What the player is doing with roads right now: the choices of the panel and the points placed so far. Knows nothing of the screen.</summary>
public sealed class RoadTool
{
    /// <summary>A click this near a road's edge still means the road.</summary>
    const float ClickReach = 2 * RoadRules.UnitsPerMetre;

    readonly List<Vector3> _points = [];

    public bool On { get; private set; }
    public bool Removing { get; private set; }
    public RoadKind Kind { get; set; } = RoadKind.Street;
    public bool Curved { get; set; }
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

        if (!Allowed(at, snapshot)) return ("Roads can only be built in and around your own outposts", null);
        if (_points.Count >= RoadRules.MostPoints) return ("This road has enough points: build it and start another from its end", null);

        if (_points.Count == 0 || Vector3.Distance(_points[^1], at) >= RoadRules.NearestPoints) _points.Add(at);
        return (null, null);
    }

    public const string NotHere = "Roads can only be built by the host of the game";

    /// <summary>Whether the viewer may build a road at a point.</summary>
    public static bool Allowed(Vector3 at, WorldSnapshot snapshot) =>
        RoadRules.Near(at, snapshot.Outposts.Where(o => o.Owner == snapshot.Viewer.Faction).Select(o => (o.Position, o.Radius)));

    /// <summary>The viewer's road at a point: the last built where two cross.</summary>
    public static Road? RoadAt(Vector3 at, RoadsView view, string owner) =>
        view.Roads.LastOrDefault(r => r.Owner == owner && RoadShape.Distance(r.Line, at.X, at.Z) <= r.Half + ClickReach);
}
