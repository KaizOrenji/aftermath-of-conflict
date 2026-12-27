using System.Numerics;
using System.Text.Json.Serialization;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace DynamicBattlefields;

internal sealed record CampLootSlot(string Tag, string Record)
{
    public bool Closed { get; set; }

    [JsonIgnore]
    internal int? RuntimeId { get; set; }
}

internal sealed class CampLoot(PopulationData data)
{
    internal const string WeaponRecord = "52295-rebirth.mod"; // Iron Club
    internal const string ArmourRecord = "2308-clothes_v1.mod"; // Rag Loincloth

    internal static string TagFor(Field field, int slot) =>
        $"kenshiprojects.dynamic-battlefields/{field.Fallen[0]:x16}/{BitConverter.DoubleToInt64Bits(field.StartedAt):x16}/{slot}";

    internal void Update(World world, int campKey, Vector3 centre, bool emit, bool expire, Field field)
    {
        foreach (var slot in field.Loot)
        {
            if (slot.Closed) continue;

            // After load, resolve the saved tag once. Within a session only the original drop's ID is valid.
            var item = slot.RuntimeId is { } id
                ? world.GroundItems.Find(id)
                : world.GroundItems.All.FirstOrDefault(candidate =>
                    candidate.Item.ModTag == slot.Tag && candidate.Item.Record == slot.Record);
            if (item is null || item.Item.ModTag != slot.Tag || item.Item.Record != slot.Record)
            {
                slot.RuntimeId = null;
                slot.Closed = true;
                continue;
            }

            if (expire)
            {
                world.GroundItems.Take(item.Id);
                slot.RuntimeId = null;
                slot.Closed = true;
            }
            else
            {
                slot.RuntimeId = item.Id;
            }
        }

        if (!emit || expire || field.Loot.Count != 0) return;

        int side = (campKey & 1) == 0 ? 1 : -1;
        if (DrySpot(world, centre, side) is not { } weaponAt ||
            DrySpot(world, centre, -side) is not { } armourAt ||
            data.Items.Create(WeaponRecord) is not { Type: FcsRecordType.Weapon } weapon ||
            data.Items.Create(ArmourRecord) is not { Type: FcsRecordType.Armour } armour)
            return;

        var weaponSlot = new CampLootSlot(TagFor(field, 0), WeaponRecord);
        var armourSlot = new CampLootSlot(TagFor(field, 1), ArmourRecord);
        weapon.ModTag = weaponSlot.Tag;
        armour.ModTag = armourSlot.Tag;
        weaponSlot.RuntimeId = world.GroundItems.Place(weapon, weaponAt, .6f, slot: null, owner: -1);
        armourSlot.RuntimeId = world.GroundItems.Place(armour, armourAt, -.6f, slot: null, owner: -1);
        field.Loot.Add(weaponSlot);
        field.Loot.Add(armourSlot);
    }

    private static Vector3? DrySpot(World world, Vector3 centre, int side)
    {
        ReadOnlySpan<Vector2> offsets = [new(36, 24), new(48, -28), new(68, 0), new(84, 36)];
        foreach (var offset in offsets)
        {
            float x = centre.X + offset.X * side;
            float z = centre.Z + offset.Y * side;
            float terrain = world.Walkability.TerrainHeight(x, z);
            if (!float.IsFinite(terrain) || terrain <= WorldWater.Height + 1 ||
                world.Walkability.AwaitsMesh(x, z) ||
                !world.Walkability.TryStand(x, z, terrain, out float y) ||
                !float.IsFinite(y) || MathF.Abs(y - terrain) > 5)
                continue;

            return new Vector3(x, y, z);
        }
        return null;
    }
}
