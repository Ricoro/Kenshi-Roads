using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;

namespace BuildableRoads.Tests.Engine;

/// <summary>A headless world with the mod's system and one outpost of the player's, 200 m around the middle.</summary>
sealed class RoadWorld : IDisposable, IResourceNodes
{
    public PopulationData Data { get; }
    public World World { get; }
    public RoadSystem System { get; }
    public int Player { get; }
    public int Others { get; }
    public List<ResourceNode> Rocks { get; } = [];

    public RoadWorld()
    {
        var file = new FcsFile();
        file.Records.AddRange([
            Rec("204-gamedata.base", FcsRecordType.Faction), Rec("others", FcsRecordType.Faction), Rec("iron", FcsRecordType.Building),
            Rec("iron rock", FcsRecordType.FoliageMesh, r =>
            {
                r.References["building type"] = [new("iron", 0, 0, 0)];
                r.Floats["road avoidance"] = 20;
                r.Floats["max height"] = 1.5f;
            }),
        ]);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        Data = PopulationData.Create(db, []);
        Data.ResourceNodes = this;
        (Player, Others) = (Data.PlayerFaction, Data.FactionIndex("others"));
        System = new RoadSystem(Data);
        World = new World(new WorldSettings { Seed = 1 }, new OpenGroundWalkability((_, _) => 300), [new PlayerSystem(), System]);
        World.Player.Faction = Player;
        Outpost(Player, 0);
        World.RunTick();
    }

    public void Outpost(int owner, float x) => World.Buildings.AddTown(new Vector3(x, 300, 0), owner, "Home").Override = 2000;

    static FcsRecord Rec(string id, FcsRecordType type, Action<FcsRecord>? fill = null)
    {
        var r = new FcsRecord { StringId = id, Name = id, RecordType = type, Flags = 0x10 };
        fill?.Invoke(r);
        return r;
    }

    public void Give(SimCommand order)
    {
        World.Commands.Enqueue(order with { Tick = World.Tick });
        World.RunTick();
        World.RunTick();
    }

    /// <summary>What the player's interface sees. This small world has no production system to list the outposts, nor a population to name the viewer.</summary>
    public WorldSnapshot Shown => World.Snapshot with
    {
        Outposts = [.. World.Buildings.Towns.Select(t => new OutpostSnapshot(t.Number, t.Name, t.Position, t.Radius, t.Owner, false, default!))],
        Viewer = World.Snapshot.Viewer with { Faction = Player, FactionId = "204-gamedata.base" },
    };

    public IReadOnlyList<Road> Build(RoadKind kind, bool curved, params Vector3[] points)
    {
        Give(new BuildRoad(kind, curved, points) { Tick = 0 });
        return System.View!.Roads;
    }

    public IReadOnlyList<ResourceNode> Near(int resource, float x, float z, float range) =>
        [.. Rocks.Where(r => Vector2.Distance(new(r.Position.X, r.Position.Z), new(x, z)) <= range)];

    public void Dispose() => World.Dispose();
}
