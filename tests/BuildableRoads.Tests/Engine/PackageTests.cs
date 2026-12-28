using System.Reflection;
using System.Runtime.CompilerServices;
using Meitou.Content;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace BuildableRoads.Tests.Engine;

/// <summary>The mod's folder as a player installs it, when <c>tools/package.sh</c> made it (MEITOU_MOD_FOLDER names it).</summary>
public class PackageTests
{
    static string Folder => Environment.GetEnvironmentVariable("MEITOU_MOD_FOLDER") is { Length: > 0 } set
        ? set : Path.Combine(AppContext.BaseDirectory, "mod");

    static CodeModVersion EngineVersion
    {
        get
        {
            var v = typeof(ModHost).Assembly.GetName().Version!;
            return new CodeModVersion(v.Major, v.Minor, v.Build);
        }
    }

    /// <summary>
    /// Compiles every method of the mod, the window's too, which finds each engine member it calls. With ModDll this shows a build made against
    /// one release still fits another.
    /// </summary>
    [Fact]
    public void Every_engine_member_the_mod_uses_is_there()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        int count = 0;
        foreach (var type in typeof(BuildableRoadsMod).Assembly.GetTypes().Where(t => t.FullName!.StartsWith("BuildableRoads.") && !t.FullName.Contains(".Tests.")))
        {
            if (type.ContainsGenericParameters) continue;

            foreach (var method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
            {
                if (method.IsAbstract || method.ContainsGenericParameters) continue;

                RuntimeHelpers.PrepareMethod(method.MethodHandle);
                count++;
            }
        }

        Assert.True(count > 60, $"only {count} methods");
    }

    [Fact]
    public void The_manifest_is_one_the_engine_takes()
    {
        var manifest = CodeModManifest.Read(Path.Combine(Folder, "meitou.json"));

        Assert.Equal("buildable-roads", manifest.Id);
        Assert.False(manifest.ServerOnly);
        Assert.Equal(typeof(BuildableRoadsMod).FullName, manifest.Entry);
    }

    [Fact]
    public void The_data_file_is_valid_and_changes_nothing() =>
        Assert.Empty(FcsReader.ReadFile(Path.Combine(Folder, "BuildableRoads.mod")).Records);

    [Fact]
    public void The_packaged_mod_starts_in_the_engine()
    {
        if (!File.Exists(Path.Combine(Folder, "BuildableRoads.dll"))) Assert.Skip("run tools/package.sh and set MEITOU_MOD_FOLDER");

        Assert.SkipWhen(typeof(BuildableRoadsMod).Assembly != typeof(PackageTests).Assembly, "the tests hold the DLL themselves (ModDll)");

        using var w = new RoadWorld();
        var info = new ModInfo("BuildableRoads", Path.Combine(Folder, "BuildableRoads.mod"), ModSource.Local);
        var host = ModHost.Load(new ModHostOptions([info], null!, w.Data, () => null, GameVersion: EngineVersion));

        Assert.Empty(host.Refused);
        Assert.Empty(host.Notices);
        Assert.Single(host.Mods);
    }
}
