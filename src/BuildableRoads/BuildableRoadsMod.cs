using Meitou.Modding;
using Meitou.Simulation;

namespace BuildableRoads;

/// <summary>The mod's entry: what it adds to the game.</summary>
public sealed class BuildableRoadsMod : IMod
{
    public const string Id = "buildable-roads";

    public void Initialize(ModContext context)
    {
        RoadClearing.Install(context.Harmony, context.Log);
        context.AddSystem("roads", build => new RoadSystem(build.Data), SystemAnchor.End);
        _ = new RoadUi(context);
    }
}
