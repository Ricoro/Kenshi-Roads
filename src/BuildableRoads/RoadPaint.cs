using System.Buffers.Binary;
using Meitou.Data.World;

namespace BuildableRoads;

/// <summary>
/// Turns the roads into patches of the game's ground map, one for each block of the map they touch. A patch holds the pixels of a road and of a strip
/// beside it; those, and only those, are kept clear of foliage (<see cref="RoadClearing"/>).
/// </summary>
public static class RoadPaint
{
    /// <summary>The start the engine gives the ids of this mod's patches.</summary>
    public const string Prefix = BuildableRoadsMod.Id + "/";
    /// <summary>The side of a block and of one of the game's own map files, in pixels.</summary>
    public const int Block = 128, Tile = 1024;
    /// <summary>The side of a pixel on the ground.</summary>
    public const float Pixel = (float)WorldLayout.WorldSize / MapSize;
    const int MapSize = 8192;
    /// <summary>The strip beside a road that is kept clear too: narrower, and the coarse grass map lets blades onto the road.</summary>
    public const float Margin = 40;
    /// <summary>The faint road value with which the game marks ground to keep clear of bushes without showing a road there.</summary>
    const byte ClearOnly = 2;

    sealed class Canvas
    {
        public readonly byte[] Road = new byte[Block * Block];
        public readonly bool[] Owned = new bool[Block * Block];
    }

    /// <summary>The middle of a pixel in the world.</summary>
    public static float Centre(int pixel) => (pixel + 0.5f) * Pixel - WorldLayout.HalfWorldSize;

    /// <summary>The pixel under a world coordinate, which may lie off the map.</summary>
    public static int PixelOf(float at) => (int)MathF.Floor((at + WorldLayout.HalfWorldSize) / Pixel);

    /// <summary>The patches the roads need, their ids without <see cref="Prefix"/>.</summary>
    /// <param name="tile">The game's own map file by its column and row, as RGBA bytes.</param>
    /// <param name="paint">All the patches in force: another mod's show through beside a road.</param>
    /// <param name="clearGrass">Also take the grass out of the map (<see cref="RoadClearing.Active"/> does it better).</param>
    public static List<MapPatch> Patches(IEnumerable<Road> roads, Func<int, int, byte[]> tile, MapPatches paint, bool clearGrass)
    {
        var blocks = new SortedDictionary<(int Row, int Column), Canvas>();
        var gaps = new HashSet<Gap>();
        foreach (var road in roads)
        {
            for (int i = 0; i + 1 < road.Line.Count; i++) Draw(blocks, road, i);
            gaps.UnionWith(road.Gaps);
        }

        foreach (var gap in gaps) Leave(blocks, gap);

        MapPatch[] others = [.. paint.All.Where(p => !p.Id.StartsWith(Prefix, StringComparison.Ordinal))];
        var patches = new List<MapPatch>();
        foreach (var ((row, column), canvas) in blocks)
        {
            if (!canvas.Owned.Contains(true)) continue;

            int column0 = column * Block, row0 = row * Block;
            var under = tile(column0 / Tile, row0 / Tile);
            var samples = new uint[Block * Block];
            for (int i = 0; i < samples.Length; i++)
            {
                if (!canvas.Owned[i]) continue;

                int x = column0 + i % Block, z = row0 + i / Block;
                uint sample = BinaryPrimitives.ReadUInt32LittleEndian(under.AsSpan((z % Tile * Tile + x % Tile) * 4));
                foreach (var other in others)
                    if (other.TryGet(x, z, out uint over)) sample = over;

                uint road = Math.Max(sample >> 24, Math.Max(canvas.Road[i], ClearOnly));
                samples[i] = sample & (clearGrass ? 0x00FF0000u : 0x00FFFFFFu) | road << 24;
            }

            patches.Add(new MapPatch(MapKind.Paint, $"{column},{row}", column0, row0, Block, Block, samples, canvas.Owned));
        }

        return patches;
    }

    static void Draw(SortedDictionary<(int, int), Canvas> blocks, Road road, int piece)
    {
        var (from, to) = (road.Line[piece], road.Line[piece + 1]);
        float half = road.Half, fade = FadeOf(road.Kind.Width()), reach = half + MathF.Max(Margin, fade / 2);
        foreach (var (x, z) in Pixels(MathF.Min(from.X, to.X) - reach, MathF.Min(from.Z, to.Z) - reach,
                     MathF.Max(from.X, to.X) + reach, MathF.Max(from.Z, to.Z) + reach))
        {
            float distance = RoadShape.Distance(from, to, Centre(x), Centre(z));
            if (distance > reach) continue;

            var key = (z / Block, x / Block);
            if (!blocks.TryGetValue(key, out var canvas)) blocks[key] = canvas = new Canvas();
            int i = z % Block * Block + x % Block;
            canvas.Owned[i] = true;
            canvas.Road[i] = Math.Max(canvas.Road[i], (byte)(255 * Math.Clamp((half + fade / 2 - distance) / fade, 0, 1)));
        }
    }

    /// <summary>The width of the soft edge, half of it inside the road: a pixel at least, or the edge would be a row of steps.</summary>
    static float FadeOf(float width) => MathF.Max(width * 0.6f, Pixel);

    static void Leave(SortedDictionary<(int, int), Canvas> blocks, Gap gap)
    {
        foreach (var (x, z) in Pixels(gap.X - gap.Half, gap.Z - gap.Half, gap.X + gap.Half, gap.Z + gap.Half))
            if (blocks.TryGetValue((z / Block, x / Block), out var canvas)) canvas.Owned[z % Block * Block + x % Block] = false;
    }

    /// <summary>The pixels of the map that a rectangle of the world touches.</summary>
    static IEnumerable<(int X, int Z)> Pixels(float x0, float z0, float x1, float z1)
    {
        int right = Math.Min(PixelOf(x1), MapSize - 1), bottom = Math.Min(PixelOf(z1), MapSize - 1);
        for (int z = Math.Max(PixelOf(z0), 0); z <= bottom; z++)
            for (int x = Math.Max(PixelOf(x0), 0); x <= right; x++) yield return (x, z);
    }
}
