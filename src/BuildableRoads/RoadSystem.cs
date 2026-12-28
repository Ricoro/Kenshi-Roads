using System.Numerics;
using System.Text;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace BuildableRoads;

/// <summary>Order: build a road through the points.</summary>
public sealed record BuildRoad(RoadKind Kind, bool Curved, IReadOnlyList<Vector3> Points) : SimCommand, IPausedCommand;

/// <summary>Order: take away one of the sender's roads.</summary>
public sealed record RemoveRoad(int Id) : SimCommand, IPausedCommand;

/// <summary>The roads as the interface and the painter see them: a new object whenever they change, and never changed itself.</summary>
public sealed record RoadsView(IReadOnlyList<Road> Roads);

/// <summary>Holds the roads: takes the players' orders, also while paused, and keeps them in the save.</summary>
public sealed class RoadSystem(PopulationData data) : IPausedCommandHandler, ISnapshotSource, IStateHashed, IModSaveData
{
    const byte SaveVersion = 1;
    /// <summary>How finely a road's line is searched for ore rocks.</summary>
    const float SearchStep = 1000;
    /// <summary>No rock's gap is larger, whatever its record says.</summary>
    const float LargestGap = 40 * RoadRules.UnitsPerMetre;

    readonly List<Road> _roads = [];
    int _next = 1;

    /// <summary>How far each ore rock keeps from a road, by its building's record.</summary>
    Dictionary<string, float>? _rockReach;

    /// <summary>What a later version of the mod saved: kept as it is, and the roads are left alone.</summary>
    byte[]? _later;

    /// <summary>The roads; null while they are in a form this version cannot read.</summary>
    public RoadsView? View { get; private set; } = new([]);

    public object? Publish(World world) => View;

    #region Orders

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_later is not null) return;

        foreach (var command in commands)
        {
            if (command is not (BuildRoad or RemoveRoad) || world.Players.SeatOf(command)?.Faction.Index is not { } player
                || data.Relations.FactionOf(player)?.Id is not { } owner) continue;

            if (command is RemoveRoad remove)
            {
                if (_roads.RemoveAll(r => r.Id == remove.Id && r.Owner == owner) > 0) Changed();
            }
            else if (command is BuildRoad build && _roads.Count < RoadRules.MostRoads && Allowed(world, player, build))
            {
                Vector3[] points = [.. build.Points];
                _roads.Add(new Road(_next++, owner, build.Kind, build.Curved, points, Gaps(build with { Points = points })));
                Changed();
            }
        }
    }

    static bool Allowed(World world, int player, BuildRoad build)
    {
        if (!Enum.IsDefined(build.Kind) || build.Points.Count is < 2 or > RoadRules.MostPoints) return false;

        (Vector3, float)[] outposts = [.. world.Buildings.Towns.Where(t => t.Owner == player).Select(t => (t.Position, t.Radius))];
        return build.Points.All(p => float.IsFinite(p.X + p.Y + p.Z) && RoadRules.Near(p, outposts));
    }

    void Changed() => View = new RoadsView([.. _roads]);

    #endregion

    #region Ore rocks

    /// <summary>The gaps the road must leave: the game takes away a rock that stands too near road paint, and with it the mine.</summary>
    Gap[] Gaps(BuildRoad build)
    {
        if (data.ResourceNodes is not { } nodes) return [];

        var line = RoadShape.Line(build.Points, build.Curved);
        float half = build.Kind.Width() / 2;
        var gaps = new HashSet<Gap>();
        for (int i = 0; i + 1 < line.Count; i++)
        {
            int parts = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(line[i], line[i + 1]) / SearchStep));
            for (int k = 0; k < parts; k++)
            {
                var at = Vector3.Lerp(line[i], line[i + 1], (k + 0.5f) / parts);
                foreach (var rock in nodes.Near(0, at.X, at.Z, SearchStep / 2 + half + 2 * LargestGap))
                {
                    // A little more, as the game sets a rock down up to a unit from where it asks for roads. Pixels a gap touches are left out whole.
                    float reach = MathF.Min(ReachOf(rock.Record) + 2, LargestGap);
                    if (RoadShape.Distance(line, rock.Position.X, rock.Position.Z) <= half + RoadPaint.Margin + 2 * (reach + RoadPaint.Pixel))
                        gaps.Add(new Gap(rock.Position.X, rock.Position.Z, reach));
                }
            }
        }

        return [.. gaps.OrderBy(g => g.X).ThenBy(g => g.Z)];
    }

    float ReachOf(string building)
    {
        if (_rockReach is null)
        {
            _rockReach = new(StringComparer.Ordinal);
            var meshes = new Dictionary<string, FoliageMesh>();
            foreach (var record in data.Db.OfType(FcsRecordType.FoliageMesh))
            {
                var mesh = FoliageMesh.FromRecord(record, data.Db, meshes);
                if (mesh.BuildingType is { } rock)
                    _rockReach[rock.StringId] = MathF.Max(_rockReach.GetValueOrDefault(rock.StringId), mesh.RoadAvoidance * mesh.MaxScale);
            }
        }

        return _rockReach.GetValueOrDefault(building);
    }

    #endregion

    #region Saving

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_next);
        foreach (var road in _roads)
        {
            hasher.Add(road.Id);
            hasher.Add((int)road.Kind);
            hasher.Add(road.Curved);
            foreach (var point in road.Points) hasher.Add(point);
        }
    }

    public void Write(Stream stream)
    {
        if (_later is not null)
        {
            stream.Write(_later);
            return;
        }

        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(SaveVersion);
        writer.Write(_next);
        writer.Write(_roads.Count);
        foreach (var road in _roads)
        {
            writer.Write(road.Id);
            writer.Write(road.Owner);
            writer.Write((byte)road.Kind);
            writer.Write(road.Curved);
            writer.Write(road.Points.Count);
            foreach (var p in road.Points) Write3(writer, p.X, p.Y, p.Z);
            writer.Write(road.Gaps.Count);
            foreach (var gap in road.Gaps) Write3(writer, gap.X, gap.Z, gap.Half);
        }
    }

    static void Write3(BinaryWriter writer, float a, float b, float c)
    {
        writer.Write(a);
        writer.Write(b);
        writer.Write(c);
    }

    public void Read(Stream stream)
    {
        _roads.Clear();
        using var all = new MemoryStream();
        stream.CopyTo(all);
        _later = all.Length > 0 && all.GetBuffer()[0] != SaveVersion ? all.ToArray() : null;
        View = null;
        if (_later is not null) return;

        all.Position = 1;
        using var reader = new BinaryReader(all, Encoding.UTF8);
        _next = reader.ReadInt32();
        for (int i = reader.ReadInt32(); i > 0; i--)
        {
            int id = reader.ReadInt32();
            string owner = reader.ReadString();
            var kind = (RoadKind)reader.ReadByte();
            bool curved = reader.ReadBoolean();
            var points = new List<Vector3>();
            for (int k = reader.ReadInt32(); k > 0; k--) points.Add(new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
            var gaps = new List<Gap>();
            for (int k = reader.ReadInt32(); k > 0; k--) gaps.Add(new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
            _roads.Add(new Road(id, owner, kind, curved, points, gaps));
        }

        Changed();
    }

    #endregion
}
