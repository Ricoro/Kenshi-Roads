using Meitou.Content;
using Meitou.Data.World;
using Meitou.Modding;

namespace BuildableRoads;

/// <summary>Keeps the world's ground map as the roads want it. Runs on the host's frame, and does something only when the roads changed.</summary>
/// <param name="set">Puts one of the mod's patches in force.</param>
/// <param name="remove">Takes one away by its id.</param>
/// <param name="paint">All the patches in force.</param>
/// <param name="tile">The game's own map file by its column and row, as RGBA bytes.</param>
public sealed class RoadPainter(Func<MapPatch, bool> set, Func<string, bool> remove, Func<MapPatches> paint, Func<int, int, byte[]> tile)
{
    readonly Dictionary<(int, int), byte[]> _tiles = [];
    RoadsView? _done;

    public RoadPainter(ModMaps maps) : this(maps.Set, id => maps.Remove(MapKind.Paint, id), () => TerrainEditLayer.Shared.Maps.Paint, ReadTile) { }

    /// <summary>Another world is running.</summary>
    public void Forget() => _done = null;

    /// <summary>Paints what is missing and takes away what no road needs any more.</summary>
    public void Update(RoadsView? view)
    {
        if (view is null || ReferenceEquals(view, _done)) return;

        _done = view;
        var now = paint();
        var wanted = RoadPaint.Patches(view.Roads, Tile, now, clearGrass: !RoadClearing.Active);
        foreach (var patch in wanted)
            if (now.Find(RoadPaint.Prefix + patch.Id)?.Hash != patch.WithId(RoadPaint.Prefix + patch.Id).Hash) set(patch);

        var ids = wanted.Select(p => RoadPaint.Prefix + p.Id).ToHashSet();
        foreach (var patch in now.All)
            if (patch.Id.StartsWith(RoadPaint.Prefix, StringComparison.Ordinal) && !ids.Contains(patch.Id)) remove(patch.Id[RoadPaint.Prefix.Length..]);
    }

    byte[] Tile(int column, int row)
    {
        if (_tiles.TryGetValue((column, row), out var known)) return known;

        if (_tiles.Count >= 4) _tiles.Clear();   // 4 MB each
        return _tiles[(column, row)] = tile(column, row);
    }

    static byte[] ReadTile(int column, int row)
    {
        var install = GameInstall.Locate() ?? throw new DirectoryNotFoundException("the Kenshi folder was not found");
        int zones = WorldLayout.ZoneCount / TerrainMaps.OverlayTiles;
        return FoliageOverlay.ReadTile(install, new ZoneCoordinate(column * zones, row * zones));
    }
}
