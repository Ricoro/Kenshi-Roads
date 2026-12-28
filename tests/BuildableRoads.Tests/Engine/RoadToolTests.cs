using System.Numerics;
using Meitou.Data.World;

namespace BuildableRoads.Tests.Engine;

public class RoadToolTests
{
    static readonly Vector3 A = new(0, 300, 0), B = new(1000, 300, 0);

    [Fact]
    public void Clicks_place_points_and_build_gives_the_order()
    {
        using var w = new RoadWorld();
        var tool = new RoadTool { Kind = RoadKind.Main, Curved = true };
        tool.Open();
        Assert.Null(tool.Build(0));

        foreach (var at in (Vector3[])[A, A, B]) Assert.Equal((null, null), tool.Click(at, w.Shown));
        Assert.Equal([A, B], tool.Points);   // the second click on one spot counts once

        var order = Assert.IsType<BuildRoad>(tool.Build(5));
        Assert.Equal((RoadKind.Main, true, 5L), (order.Kind, order.Curved, order.Tick));
        Assert.Equal([A, B], order.Points);
        Assert.Empty(tool.Points);
        Assert.True(tool.On);
        w.Give(order);
        Assert.Single(w.System.View!.Roads);
    }

    [Fact]
    public void A_click_outside_the_outpost_says_so()
    {
        using var w = new RoadWorld();
        var tool = new RoadTool();
        var (problem, order) = tool.Click(new(9000, 300, 0), w.Shown);

        Assert.NotNull(problem);
        Assert.Null(order);
        Assert.Empty(tool.Points);
    }

    [Fact]
    public void Removing_takes_the_road_that_is_clicked()
    {
        using var w = new RoadWorld();
        w.Build(RoadKind.Path, false, A, B);
        var over = w.Build(RoadKind.Path, false, new(500, 300, -500), new(500, 300, 500))[1];
        var tool = new RoadTool();
        tool.Remove(true);

        Assert.NotNull(tool.Click(new(200, 300, 200), w.Shown).Problem);
        Assert.Equal(over.Id, Assert.IsType<RemoveRoad>(tool.Click(new(500, 300, 0), w.Shown).Order).Id);
    }

    [Fact]
    public void Undo_and_escape_go_back_step_by_step()
    {
        using var w = new RoadWorld();
        var tool = new RoadTool();
        tool.Open();
        tool.Click(A, w.Shown);
        tool.Click(B, w.Shown);
        tool.Undo();
        Assert.Equal([A], tool.Points);

        tool.Remove(true);
        tool.Cancel();
        Assert.False(tool.Removing);
        tool.Cancel();
        Assert.Empty(tool.Points);
        Assert.True(tool.On);
        tool.Cancel();
        Assert.False(tool.On);
    }

    [Fact]
    public void The_painter_brings_the_worlds_map_in_line_with_the_roads()
    {
        using var w = new RoadWorld();
        int changes = 0;
        MapPatches Paint() => w.World.Maps.Patches.Paint;
        RoadPainter New() => new(
            p => { changes++; w.Give(new Meitou.Simulation.Ground.SetMapPatch(p.WithId(RoadPaint.Prefix + p.Id)) { Tick = 0 }); return true; },
            id => { changes++; w.Give(new Meitou.Simulation.Ground.RemoveMapPatch(MapKind.Paint, RoadPaint.Prefix + id) { Tick = 0 }); return true; },
            Paint, (_, _) => new byte[1024 * 1024 * 4]);

        var painter = New();
        var road = w.Build(RoadKind.Main, false, A, B)[0];
        painter.Update(w.System.View);
        Assert.True(Paint().TryGet(RoadPaint.PixelOf(500), RoadPaint.PixelOf(0), out uint value) && value >> 24 == 255);

        int after = changes;
        painter.Update(w.System.View);
        New().Update(w.System.View);   // as after a load
        painter.Update(null);
        Assert.Equal(after, changes);

        w.Give(new RemoveRoad(road.Id) { Tick = 0 });
        painter.Update(w.System.View);
        Assert.True(Paint().IsEmpty);
    }
}
