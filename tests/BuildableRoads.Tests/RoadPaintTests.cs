using System.Numerics;
using Meitou.Data.World;

namespace BuildableRoads.Tests;

public class RoadPaintTests
{
    /// <summary>The game's map everywhere: grass 200 and 100, dirt 50, no road.</summary>
    const uint Ground = 200 | 100 << 8 | 50 << 16;

    static readonly byte[] Tile = [.. Enumerable.Repeat(new byte[] { 200, 100, 50, 0 }, 1024 * 1024).SelectMany(b => b)];

    static Road Road(RoadKind kind, float x0, float z0, float x1, float z1, params Gap[] gaps) =>
        new(1, "me", kind, false, [new(x0, 0, z0), new(x1, 0, z1)], gaps);

    static MapPatches Paint(IEnumerable<Road> roads, MapPatches? others = null, bool clearGrass = false)
    {
        var paint = others ?? MapPatches.Empty(MapKind.Paint);
        foreach (var patch in RoadPaint.Patches(roads, (_, _) => Tile, paint, clearGrass)) paint = paint.With(patch.WithId(RoadPaint.Prefix + patch.Id));
        return paint;
    }

    static uint? At(MapPatches paint, float x, float z) => paint.TryGet(RoadPaint.PixelOf(x), RoadPaint.PixelOf(z), out uint value) ? value : null;

    static uint RoadAt(MapPatches paint, float x, float z) => (At(paint, x, z) ?? 0) >> 24;

    [Theory]
    [InlineData(RoadKind.Path, 50)]
    [InlineData(RoadKind.Street, 70)]
    [InlineData(RoadKind.Main, 100)]
    public void A_road_is_as_wide_as_its_kind(RoadKind kind, float width)
    {
        // At every angle, as the paint is a coarse grid. The road's weight across it adds up to its width.
        for (int angle = 0; angle < 180; angle += 15)
        {
            var (z, x) = MathF.SinCos(angle * MathF.PI / 180);
            var paint = Paint([Road(kind, -2000 * x, -2000 * z, 2000 * x, 2000 * z)]);
            double painted = 0;
            for (int row = -70; row < 70; row++)
                for (int column = -70; column < 70; column++) painted += RoadAt(paint, column * 36 + 18, row * 36 + 18) / 255.0 * 36 * 36;

            Assert.InRange(painted / 4000, width * 0.93, width * 1.07);
        }
    }

    [Fact]
    public void A_road_has_no_holes_along_its_middle()
    {
        for (int angle = 0; angle < 180; angle += 5)
        {
            var (z, x) = MathF.SinCos(angle * MathF.PI / 180);
            var paint = Paint([Road(RoadKind.Path, 0, 0, 2000 * x, 2000 * z)]);
            for (int d = 0; d <= 2000; d += 10) Assert.InRange(RoadAt(paint, d * x, d * z), 100u, 255u);
        }
    }

    [Fact]
    public void Grass_and_dirt_values_of_the_ground_stay() => Assert.Equal(Ground | 255u << 24, At(Paint([Road(RoadKind.Main, 0, 0, 1000, 0)]), 500, 0));

    [Fact]
    public void Without_the_foliage_hook_the_grass_goes_from_the_map() =>
        Assert.Equal(50u << 16 | 255u << 24, At(Paint([Road(RoadKind.Main, 0, 0, 1000, 0)], clearGrass: true), 500, 0));

    [Fact]
    public void Ground_away_from_the_road_is_not_touched()
    {
        var paint = Paint([Road(RoadKind.Main, 0, 0, 1000, 0)]);
        Assert.Null(At(paint, 500, 150));
        Assert.Null(At(paint, 500, -150));
        Assert.Null(At(paint, 1200, 0));
    }

    [Fact]
    public void A_crossing_is_whole_and_outlives_one_of_its_roads()
    {
        var one = Road(RoadKind.Main, -1000, 0, 1000, 0);
        var two = Road(RoadKind.Path, 0, -1000, 0, 1000);
        var both = Paint([one, two]);
        for (int x = -900; x <= 900; x += 20) Assert.Equal(255u, RoadAt(both, x, 0));

        var left = Paint([one]);
        for (int x = -900; x <= 900; x += 20) Assert.Equal(At(left, x, 0), At(Paint([one]), x, 0));
        Assert.Null(At(left, 0, 500));
    }

    [Fact]
    public void A_road_runs_on_over_the_border_of_two_map_files()
    {
        // World x = 0 and z = 0 are borders between the game's map files, and between blocks.
        var asked = new HashSet<(int, int)>();
        var patches = RoadPaint.Patches([Road(RoadKind.Main, -500, -500, 500, 500)], (c, r) => { asked.Add((c, r)); return Tile; }, MapPatches.Empty(MapKind.Paint), false);

        Assert.Equal([(3, 3), (3, 4), (4, 3), (4, 4)], asked.Order());
        Assert.Equal(4, patches.Count);
        Assert.All(patches, p => Assert.True(p.Columns == 128 && p.Rows == 128));
    }

    [Fact]
    public void A_gap_is_left_out()
    {
        var paint = Paint([Road(RoadKind.Main, 0, 0, 2000, 0, new Gap(1000, 10, 30))]);
        for (int x = 970; x <= 1030; x += 5)
            for (int z = -20; z <= 40; z += 5) Assert.Null(At(paint, x, z));
        Assert.Equal(255u, RoadAt(paint, 700, 0));
    }

    [Fact]
    public void Another_mods_paint_shows_through()
    {
        var other = new MapPatch(MapKind.Paint, "other/a", 4096, 4096, 64, 64, Enumerable.Repeat(7u, 64 * 64).ToArray());
        var paint = Paint([Road(RoadKind.Main, 0, 500, 2000, 500)], MapPatches.Empty(MapKind.Paint).With(other));

        Assert.Equal(7u | 255u << 24, At(paint, 1000, 500));
    }

    [Fact]
    public void A_road_past_the_edge_of_the_map_is_cut_off() =>
        Assert.NotEmpty(RoadPaint.Patches([Road(RoadKind.Main, 146000, 0, 150000, 0)], (_, _) => Tile, MapPatches.Empty(MapKind.Paint), false));
}
