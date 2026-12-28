using Meitou.Modding;
using Meitou.Simulation;

namespace OutpostRoads;

/// <summary>The mod's entry: what it adds to the game.</summary>
public sealed class OutpostRoadsMod : IMod
{
    public const string Id = "outpost-roads";

    public void Initialize(ModContext context)
    {
        RoadClearing.Install(context.Harmony, context.Log);
        context.AddSystem("roads", build => new RoadSystem(build.Data), SystemAnchor.End);
        _ = new RoadUi(context);
    }
}
