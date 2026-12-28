using System.Numerics;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;

namespace BuildableRoads.Tests.Engine;

public class RoadSystemTests
{
    static readonly Vector3 A = new(0, 300, 0), B = new(1000, 300, 0);

    static byte[] Save(RoadSystem system)
    {
        var stream = new MemoryStream();
        system.Write(stream);
        return stream.ToArray();
    }

    [Fact]
    public void A_road_is_built_and_shown_and_removed()
    {
        using var w = new RoadWorld();
        var road = Assert.Single(w.Build(RoadKind.Main, true, A, B));

        Assert.Equal((RoadKind.Main, true, "204-gamedata.base"), (road.Kind, road.Curved, road.Owner));
        Assert.Equal([A, B], road.Points);
        Assert.Same(w.System.View, w.World.Snapshot.Extra<RoadsView>());

        w.Give(new RemoveRoad(road.Id) { Tick = 0 });
        Assert.Empty(w.System.View!.Roads);
    }

    [Fact]
    public void Roads_are_built_while_the_game_is_paused()
    {
        using var w = new RoadWorld();
        long tick = w.World.Tick;
        w.World.Commands.Enqueue(new BuildRoad(RoadKind.Path, false, [A, B]) { Tick = tick });
        w.World.ApplyPausedInterfaceCommands();

        Assert.Single(w.World.Snapshot.Extra<RoadsView>()!.Roads);
        Assert.Equal(tick, w.World.Tick);
    }

    [Fact]
    public void A_road_must_be_in_or_just_outside_an_own_outpost()
    {
        using var w = new RoadWorld();
        w.Outpost(w.Others, 50000);

        Assert.Single(w.Build(RoadKind.Path, false, A, new(2900, 300, 0)));
        Assert.Single(w.Build(RoadKind.Path, false, A, new(3100, 300, 0)));
        Assert.Single(w.Build(RoadKind.Path, false, new(50000, 300, 0), new(50100, 300, 0)));
    }

    [Fact]
    public void Broken_orders_are_refused()
    {
        using var w = new RoadWorld();
        w.Build(RoadKind.Path, false, A);
        w.Build(RoadKind.Path, false, A, new(float.NaN, 0, 0));
        w.Build((RoadKind)9, false, A, B);
        w.Build(RoadKind.Path, false, [.. Enumerable.Repeat(A, RoadRules.MostPoints + 1)]);
        w.Give(new RemoveRoad(77) { Tick = 0 });

        Assert.Empty(w.System.View!.Roads);
    }

    [Fact]
    public void Ore_rocks_beside_the_road_get_a_gap()
    {
        using var w = new RoadWorld();
        w.Rocks.Add(new ResourceNode(new(500, 300, 60), 1, 25, "iron"));
        w.Rocks.Add(new ResourceNode(new(500, 300, 900), 1, 25, "iron"));
        var road = Assert.Single(w.Build(RoadKind.Main, false, A, B));

        var gap = Assert.Single(road.Gaps);
        Assert.Equal((500f, 60f), (gap.X, gap.Z));
        Assert.True(gap.Half >= 20 * 3, $"{gap.Half} is within the 20 x 3 the rock keeps from roads");
    }

    [Fact]
    public void Roads_come_back_from_a_save()
    {
        using var w = new RoadWorld();
        w.Rocks.Add(new ResourceNode(new(500, 300, 0), 1, 25, "iron"));
        w.Build(RoadKind.Main, true, A, B, new(1000, 300, 1000));
        w.Build(RoadKind.Path, false, A, B);
        var save = Save(w.System);

        using var other = new RoadWorld();
        other.System.Read(new MemoryStream(save));
        Assert.Equal(save, Save(other.System));
        Assert.Equal(2, other.System.View!.Roads.Count);
        Assert.Equal(3, other.Build(RoadKind.Path, false, A, B).Select(r => r.Id).Distinct().Count());
    }

    [Fact]
    public void What_a_later_version_saved_is_kept_as_it_is()
    {
        byte[] later = [99, 1, 2, 3];
        using var w = new RoadWorld();
        w.System.Read(new MemoryStream(later));

        Assert.Null(w.System.View);
        w.Give(new BuildRoad(RoadKind.Path, false, [A, B]) { Tick = 0 });
        Assert.Equal(later, Save(w.System));
    }
}
