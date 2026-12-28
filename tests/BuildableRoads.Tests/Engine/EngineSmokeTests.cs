using Meitou.Simulation;

namespace BuildableRoads.Tests.Engine;

public class EngineSmokeTests
{
    sealed class Counter : ITickSystem
    {
        public int Ran;
        public void SlowWorld(World world) => Ran++;
    }

    [Fact]
    public void A_world_ticks_with_an_extra_system()
    {
        var counter = new Counter();
        using var world = new World(new WorldSettings { Seed = 1 }, new OpenGroundWalkability((_, _) => 0), [counter]);
        for (int i = 0; i < 3; i++) world.RunTick();

        Assert.Equal(3, counter.Ran);
    }
}
