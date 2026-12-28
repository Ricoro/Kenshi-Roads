using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;

namespace BuildableRoads.Tests.Engine;

/// <summary>The engine's own placing of grass and plants over a road, on flat ground covered with everything.</summary>
public class FoliageTests
{
    const uint Biome = 0x112233;
    static readonly ZoneCoordinate Zone = new(32, 32);   // its corner is the world's middle
    static readonly byte[] Tile = [.. Enumerable.Repeat(new byte[] { 255, 255, 0, 0 }, 1024 * 1024).SelectMany(b => b)];
    static readonly FoliageGround Flat = new(0, 0, [.. Enumerable.Repeat(300f, FoliageGround.Size * FoliageGround.Size)]);

    static GameRecord Record(string id, FcsRecordType type)
    {
        var file = new FcsFile();
        file.Records.Add(new FcsRecord { StringId = id, Name = id, RecordType = type, Flags = 0x10 });
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db.Find(id)!;
    }

    static FoliageMesh Mesh(string id, float avoid, bool ore = false) => new()
    {
        Record = Record(id, FcsRecordType.FoliageMesh), MeshPath = id + ".mesh", RoadAvoidance = avoid, LimitToGrassAreas = !ore, AvoidTowns = false,
        BuildingType = ore ? Record("iron", FcsRecordType.Building) : null,
    };

    static FoliageCatalog Catalog(float oreAvoids)
    {
        var catalog = new FoliageCatalog();
        var grass = new FoliageLayer { StringId = "1-test" };
        grass.Grass.Add((new FoliageGrass { StringId = "5-test", Density = 20 }, 0));
        grass.Grass.Add((new FoliageGrass { StringId = "6-test", Density = 20 }, 1));
        var plants = new FoliageLayer { StringId = "2-test" };
        plants.Meshes.AddRange([(Mesh("tree", 10), 3000), (Mesh("cactus", 0), 3000), (Mesh("ore", oreAvoids, ore: true), 1000)]);
        catalog.ByBiome[Biome] = [grass, plants];
        return catalog;
    }

    static FoliageZone Place(MapPatches paint, float oreAvoids = 0) =>
        FoliageLayout.Place(new FoliageZoneInput
        {
            Zone = Zone, Ground = Flat, Overlay = new FoliageOverlay(Zone, Tile, paint), Biomes = [Biome], BiomeAt = (_, _) => Biome,
        }, Catalog(oreAvoids));

    static MapPatches Paint(params Road[] roads)
    {
        var paint = MapPatches.Empty(MapKind.Paint);
        foreach (var patch in RoadPaint.Patches(roads, (_, _) => Tile, paint, clearGrass: false)) paint = paint.With(patch.WithId(RoadPaint.Prefix + patch.Id));
        return paint;
    }

    static readonly Road Across = new(1, "me", RoadKind.Street, true, [new(-300, 0, 200), new(2000, 0, 1500), new(2500, 0, 3500), new(4900, 0, 4400)], []);

    static float[] Blades(FoliageZone zone) => [.. zone.Grass.SelectMany(g => FoliageGrassField.Blades(g, Flat, 0, 0, WorldLayout.ZoneSize))];

    [Fact]
    public void Nothing_but_ore_stands_on_a_road()
    {
        var paint = Paint(Across);
        var zone = Place(paint);
        Assert.Contains(zone.Instances, i => i.Mesh.Name == "cactus" && OnRoad(i.Position));   // the paint alone does not do it
        int ore = zone.Resources;

        RoadClearing.Clear(zone, paint);

        Assert.DoesNotContain(zone.Instances, i => i.Mesh.BuildingType is null && OnRoad(i.Position));
        Assert.Equal(ore, zone.Instances.Count(i => i.Mesh.BuildingType is not null));
    }

    [Fact]
    public void No_blade_of_grass_grows_on_a_road()
    {
        var paint = Paint(Across);
        var zone = Place(paint);
        RoadClearing.Clear(zone, paint);
        var blades = Blades(zone);

        Assert.True(blades.Length / FoliageGrassField.Stride > 5000, $"{blades.Length} is no meadow");
        for (int i = 0; i < blades.Length; i += FoliageGrassField.Stride)
            Assert.True(RoadShape.Distance(Across.Line, blades[i], blades[i + 2]) > Across.Half, $"grass at {blades[i]}, {blades[i + 2]}");
    }

    [Fact]
    public void Everything_farther_than_thirteen_metres_from_a_road_stays_as_it_was()
    {
        var before = Place(MapPatches.Empty(MapKind.Paint));
        var paint = Paint(Across);
        var after = Place(paint);
        RoadClearing.Clear(after, paint);

        Assert.Equal(before.Instances.Select(i => i.Position).Where(Far), after.Instances.Select(i => i.Position).Where(Far));
        for (int g = 0; g < 2; g++)
            for (int x = 20; x < WorldLayout.ZoneSize; x += 40)
                for (int z = 20; z < WorldLayout.ZoneSize; z += 40)
                    if (Far(new(x, 0, z)))
                        Assert.Equal(FoliageGrassField.DensityAt(before.Grass[g], x, z), FoliageGrassField.DensityAt(after.Grass[g], x, z));

        static bool Far(Vector3 p) => RoadShape.Distance(Across.Line, p.X, p.Z) > Across.Half + 130;
    }

    [Fact]
    public void Ore_that_keeps_off_roads_stays_with_its_gap()
    {
        const float avoids = 10;
        var before = Place(MapPatches.Empty(MapKind.Paint), avoids);
        var ore = before.Instances.Where(i => i.Mesh.BuildingType is not null).ToList();
        float reach = avoids * ore[0].Mesh.MaxScale + 2;

        var with = Place(Paint(Across), avoids);
        Assert.True(with.Resources < before.Resources, "the road takes ore away by itself");

        var paint = Paint(Across with { Gaps = [.. ore.Select(i => new Gap(i.Position.X, i.Position.Z, reach))] });
        var spared = Place(paint, avoids);
        RoadClearing.Clear(spared, paint);
        Assert.Equal(ore.Select(i => i.Position), spared.Instances.Where(i => i.Mesh.BuildingType is not null).Select(i => i.Position));
    }

    [Fact]
    public void Another_mods_paint_clears_nothing()
    {
        var other = MapPatches.Empty(MapKind.Paint).With(new MapPatch(MapKind.Paint, "other/a", 4096, 4096, 128, 128, new uint[128 * 128]));
        var zone = Place(MapPatches.Empty(MapKind.Paint));
        int count = zone.Instances.Count;
        RoadClearing.Clear(zone, other);

        Assert.Equal(count, zone.Instances.Count);
        Assert.NotEmpty(Blades(zone));
    }

    [Fact]
    public void The_hook_fits_the_engine()
    {
        var harmony = new Harmony("buildable-roads-test");
        var said = new List<string>();
        try
        {
            RoadClearing.Install(harmony, said.Add);

            Assert.Empty(said);
            Assert.True(RoadClearing.Active);
            Assert.Equal("Place", Assert.Single(harmony.GetPatchedMethods()).Name);
        }
        finally
        {
            harmony.UnpatchAll("buildable-roads-test");
        }
    }

    /// <summary>The whole way the game goes for a zone it shows, over a map of one biome made up here.</summary>
    [Fact]
    public void The_hook_clears_the_zones_the_engine_loads()
    {
        var zone = new ZoneCoordinate(0, 0);
        const float corner = -WorldLayout.HalfWorldSize;
        var road = new Road(1, "me", RoadKind.Main, false, [new(corner, 0, corner + 2000), new(corner + 4600, 0, corner + 2500)], []);
        var layer = new TerrainEditLayer();
        layer.PublishMaps(GroundMaps.Empty.With(Paint(road)));
        bool On(FoliageInstance i) => RoadShape.Distance(road.Line, i.Position.X, i.Position.Z) <= road.Half;

        string root = Directory.CreateTempSubdirectory("buildable-roads").FullName;
        var harmony = new Harmony("buildable-roads-test");
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "data"));
            File.WriteAllBytes(Path.Combine(root, "data", "gamedata.base"), []);
            var world = StandIn(GameInstall.Open(root), layer);
            Assert.Contains(world.Load(zone).Zone.Instances, On);

            RoadClearing.Install(harmony, _ => { });
            var loaded = world.Load(zone);
            Assert.True(loaded.Zone.Instances.Count > 1000);
            Assert.DoesNotContain(loaded.Zone.Instances, i => i.Mesh.BuildingType is null && On(i));
            Assert.All(loaded.Zone.Grass, g => Assert.Equal(0, FoliageGrassField.DensityAt(g, corner + 2300, corner + 2250)));
            Assert.All(loaded.Zone.Grass, g => Assert.Equal(1, FoliageGrassField.DensityAt(g, corner + 2300, corner + 1000)));
        }
        finally
        {
            harmony.UnpatchAll("buildable-roads-test");
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>The engine's foliage with the files it would read set directly, as there is no game here.</summary>
    static FoliageWorld StandIn(GameInstall install, TerrainEditLayer layer)
    {
        var blend = new MemoryStream();
        blend.Write("KBI1"u8);
        uint[] slots = [Biome, .. new uint[BlendInfoFile.SlotsPerCell - 1]];
        foreach (uint value in (uint[])[1, 1, .. slots, 2]) blend.Write(BitConverter.GetBytes(value));   // one cell, its biomes, its tree's size
        blend.WriteByte(1 << 5 | 1);   // one biome in it, the first

        var (db, levels) = (new GameDatabase(), new WorldLevelData());
        var tiles = new System.Collections.Concurrent.ConcurrentDictionary<(int, int), Lazy<byte[]>> { [(0, 0)] = new(() => Tile) };
        var world = new FoliageWorld(install, db, levels, Catalog(0), tiles) { Terrain = layer };
        var map = TerrainHeightmap.Open(new MemoryStream(FlatTiff(300)));
        void Set(string field, object? value) => typeof(FoliageWorld).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(world, value);
        Set("_blend", BlendInfoFile.Read(blend.ToArray()));
        Set("_biomes", new FoliageBiomeMap(1, [0x11, 0x22, 0x33, 255]));
        Set("_map", map);
        Set("_towns", new List<FoliageTown>());
        Set("_townsOwned", FoliageWorld.PlayerTowns);
        Set("_floors", typeof(FoliageWorld).Assembly.GetType("Meitou.Data.World.FoliageFloors")!
            .GetMethod("For", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [install, db, levels, map]));
        return world;
    }

    /// <summary>A square 16-bit grey TIFF of one height.</summary>
    static byte[] FlatTiff(int side)
    {
        var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("II"u8);
        w.Write((ushort)42);
        w.Write(8 + side * side * 2);
        for (int i = 0; i < side * side; i++) w.Write((ushort)8000);
        (int Tag, int Value)[] entries = [(256, side), (257, side), (258, 16), (259, 1), (262, 1), (273, 8), (277, 1), (278, side), (279, side * side * 2)];
        w.Write((ushort)entries.Length);
        foreach (var (tag, value) in entries)
        {
            w.Write((ushort)tag);
            w.Write((ushort)4);
            w.Write(1);
            w.Write(value);
        }

        w.Write(0);
        return stream.ToArray();
    }

    static bool OnRoad(Vector3 at) => RoadShape.Distance(Across.Line, at.X, at.Z) <= Across.Half;
}
