using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace DynamicBattlefields;

internal sealed class CampDecor(PopulationData data)
{
    internal const string LayoutRecord = "dynamic-battlefields:abandoned-camp";
    private const float DryClearance = 2;
    private const float SurfaceSlack = 5;
    private const float MaxGrade = 0.176327f; // tan(10 degrees)
    private const float StockScale = 1.1f;

    private static readonly Vector2[] FootprintSamples =
    [
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(0.707107f, 0.707107f), new(-0.707107f, 0.707107f),
        new(0.707107f, -0.707107f), new(-0.707107f, -0.707107f)
    ];

    internal bool TryPlace(World world, int campKey, Vector3 centre, bool tent, bool debris)
    {
        if (world.NestBuildings.RecordOf(campKey) is { } existing && existing != LayoutRecord)
            return false;

        var at = new Vector2(centre.X, centre.Z);
        float yaw = ((uint)campKey % 16) * MathF.Tau / 16;
        Vector2 forward = new(MathF.Sin(yaw), MathF.Cos(yaw));
        Vector2 right = new(forward.Y, -forward.X);
        var meshes = new List<NestMesh>(4);

        // NestMesh uses the part's stock material but has no building behaviour or fire effects.
        if (!TrySite(world.Walkability, at, 8, out var fire) ||
            !Add(meshes, "16847-nodes_otto1.mod", fire, yaw))
            return false;

        if (tent &&
            (!TrySite(world.Walkability, at + 36 * forward, 27, out var shelter) ||
             !Add(meshes, "12849-nodes_otto.mod", shelter, yaw) ||
             !Add(meshes, "12844-nodes_otto.mod", shelter, yaw)))
            return false;

        if (debris &&
            (!TrySite(world.Walkability, at + 19 * right - 12 * forward, 6, out var barrel) ||
             !Add(meshes, "56062-Newwworld.mod", barrel, yaw)))
            return false;

        world.NestBuildings.Set(campKey, new NestLayout([], meshes, []), -1, at, LayoutRecord);
        return true;
    }

    internal static void Remove(World world, int campKey)
    {
        if (world.NestBuildings.RecordOf(campKey) == LayoutRecord)
            world.NestBuildings.Remove(campKey);
    }

    private bool Add(List<NestMesh> meshes, string partId, Vector3 position, float yaw)
    {
        if (data.Db.Find(partId)?.GetPath("phs or mesh") is not { Length: > 0 } mesh)
            return false;
        meshes.Add(new NestMesh(partId, mesh, position, yaw, StockScale));
        return true;
    }

    private static bool TrySite(IWalkability walk, Vector2 centre, float radius, out Vector3 position)
    {
        position = default;
        if (!float.IsFinite(centre.X) || !float.IsFinite(centre.Y) ||
            !DryGround(walk, centre, out float terrain))
            return false;

        foreach (var direction in FootprintSamples)
            if (!DryGround(walk, centre + radius * direction, out float sample) ||
                MathF.Abs(sample - terrain) > radius * MaxGrade)
                return false;

        position = new Vector3(centre.X, terrain, centre.Y);
        return true;
    }

    private static bool DryGround(IWalkability walk, Vector2 point, out float terrain)
    {
        terrain = walk.TerrainHeight(point.X, point.Y);
        return float.IsFinite(terrain) && terrain > WorldWater.Height + DryClearance &&
               !walk.AwaitsMesh(point.X, point.Y) &&
               walk.TryStand(point.X, point.Y, terrain, out float surface) &&
               MathF.Abs(surface - terrain) <= SurfaceSlack &&
               walk.InteriorNear(new Vector3(point.X, terrain, point.Y), SurfaceSlack) is null;
    }
}

