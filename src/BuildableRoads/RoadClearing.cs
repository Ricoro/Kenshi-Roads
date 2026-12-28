using HarmonyLib;
using Meitou.Data.World;

namespace BuildableRoads;

/// <summary>
/// Keeps grass, bushes, trees and stones off the roads. The game keeps only some of them off its own roads, and never the grass, so this takes the
/// rest out of each zone's foliage right after the game placed it: what is drawn, walked around and heard follows alike. Ore rocks stay.
/// </summary>
public static class RoadClearing
{
    /// <summary>Whether the game's foliage goes through here. If not, the paint itself takes the grass away (<see cref="RoadPaint.Patches"/>).</summary>
    public static bool Active { get; private set; }

    /// <summary>Hooks the game's placing of a zone. A game version where that has changed leaves the mod working without the hook.</summary>
    public static void Install(Harmony harmony, Action<string> log)
    {
        Active = false;
        try
        {
            var place = AccessTools.GetDeclaredMethods(typeof(FoliageWorld)).Single(m => m.Name == "Place"
                && m.ReturnType == typeof((FoliageZone Zone, FoliageGround? Ground))
                && m.GetParameters().Any(p => p.Name == "maps" && p.ParameterType == typeof(GroundMaps)));
            harmony.Patch(place, postfix: new HarmonyMethod(typeof(RoadClearing), nameof(AfterPlace)));
            Active = true;
        }
        catch (Exception e)
        {
            log($"the foliage hook does not fit this game version, so some bushes and stones can stand on roads: {e.Message}");
        }
    }

    static void AfterPlace(GroundMaps maps, (FoliageZone Zone, FoliageGround? Ground) __result) => Clear(__result.Zone, maps.Paint);

    /// <summary>Takes the foliage off the roads of a zone placed with <paramref name="paint"/>. Any thread.</summary>
    public static void Clear(FoliageZone zone, MapPatches paint)
    {
        if (paint.IsEmpty) return;

        const int side = ZonePixels + 2 * Around;
        int column0 = zone.Zone.X * ZonePixels - Around, row0 = zone.Zone.Y * ZonePixels - Around;
        bool[]? cleared = null;
        foreach (var patch in paint.All)
        {
            if (!patch.Id.StartsWith(RoadPaint.Prefix, StringComparison.Ordinal) || !patch.Touches(column0, row0, column0 + side, row0 + side)) continue;

            cleared ??= new bool[side * side];
            for (int row = Math.Max(patch.Row0, row0); row < Math.Min(patch.Row1, row0 + side); row++)
                for (int column = Math.Max(patch.Column0, column0); column < Math.Min(patch.Column1, column0 + side); column++)
                    if (patch.Owns(column - patch.Column0, row - patch.Row0)) cleared[(row - row0) * side + column - column0] = true;
        }

        if (cleared is null) return;

        // On a road: the middle of a pixel of it lies within one pixel's length each way.
        bool OnRoad(float x, float z)
        {
            int left = RoadPaint.PixelOf(x - RoadPaint.Pixel / 2) - column0, top = RoadPaint.PixelOf(z - RoadPaint.Pixel / 2) - row0;
            for (int j = top; j <= top + 1; j++)
                for (int i = left; i <= left + 1; i++)
                    if ((uint)i < side && (uint)j < side && cleared[j * side + i]) return true;
            return false;
        }

        zone.Instances.RemoveAll(i => i.Mesh.BuildingType is null && OnRoad(i.Position.X, i.Position.Z));
        zone.Emitters.RemoveAll(e => OnRoad(e.Origin.X, e.Origin.Z));

        const int texels = FoliageGround.Size;
        foreach (var grass in zone.Grass)
        {
            // Where the game reads the density's texel k: half a texel past the zone's edge, the 129 of them over 127 cells.
            float step = (grass.X1 - grass.X0) / (texels - 2);
            for (int j = 0; j < texels; j++)
                for (int i = 0; i < texels; i++)
                    if (grass.Density[j * texels + i] != 0 && OnRoad(grass.X0 + (i - 0.5f) * step, grass.Z0 + (j - 0.5f) * step))
                        grass.Density[j * texels + i] = 0;
        }
    }

    /// <summary>The pixels along a zone.</summary>
    const int ZonePixels = 128;
    /// <summary>Pixels past the zone's edge that still matter to it.</summary>
    const int Around = 2;
}
