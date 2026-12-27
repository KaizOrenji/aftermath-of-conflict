using System.Numerics;
using System.Text.Json;
using Meitou.Data.Gameplay;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Population;

namespace DynamicBattlefields;

public sealed class BattlefieldsMod : IMod
{
    public void Initialize(ModContext context)
    {
        context.AddTranslations("dynamic-battlefields");
        var settings = new BattlefieldSettings();
        context.AddSettings(settings);
        var map = new BattlefieldMap(context);
        context.AddUi(map);
        context.AddSystem("battlefields", build => new BattlefieldSystem(build.Data, map, settings), SystemAnchor.End);
    }
}

public sealed class BattlefieldSettings
{
    [Setting("Track battles between NPC factions")]
    public bool TrackNpcBattles { get; set; } = true;

    [Setting("Create abandoned camps")]
    public bool CreateCamps { get; set; } = true;

    [Setting("Spawn optional salvage (disabled by default)")]
    public bool GenerateSalvage { get; set; }
}

internal sealed class BattlefieldMap(ModContext context) : IUiExtension
{
    private UiMapMarker[] _markers = [];
    public string Id => "dynamic-battlefields-map";
    public void Register(UiRegistration registration) => registration.AddMapMarkers(_ => Volatile.Read(ref _markers));

    public void Publish(IEnumerable<Field> fields, double now)
    {
        var markers = fields.Where(field => field.ExpiresAt > now).Select(field =>
            new UiMapMarker(new Vector2(field.X, field.Z), "SmallPlace", new Vector4(.89f, .43f, .32f, 1),
                context.Tr("Conflict aftermath"), context.Tr(field.PlayerFight ? "{1} opponents fell here recently." : "{1} combatants fell here recently.", field.Fallen.Count) + (field.CampKey != 0 ? " " + context.Tr("Abandoned shelter nearby.") : ""), FromLevel: 1));
        Volatile.Write(ref _markers, markers.ToArray());
    }
}

internal sealed record Field(float X, float Z, double StartedAt)
{
    public double ExpiresAt { get; set; }
    public List<ulong> Fallen { get; init; } = [];
    public string? FirstFaction { get; init; }
    public string? SecondFaction { get; init; }
    public bool PlayerFight { get; init; } = true;
    public double? LastFallenAt { get; set; }
    public int CampKey { get; set; }
    public List<CampLootSlot> Loot { get; init; } = [];
}

internal sealed class BattlefieldSystem(PopulationData data, BattlefieldMap map, BattlefieldSettings settings) : ICombatHitObserver, IWorldReady, IModSaveData, IStateHashed
{
    private const float GroupRadius = 700;
    private const double FormationHours = 2;
    private const double MarkerHours = 24;
    private const int MinimumFallen = 3;
    private const int MaxFields = 64;
    private const int MaxFallen = 64;
    private const int MaxCamps = 8;
    private const int MaxPending = MaxFields * MaxFallen;
    private const double CampHours = 72;
    private const double TentHours = 48;
    private const double DebrisHours = 36;
    private const double LootHours = 24;
    private const double QuietHours = .25;

    private readonly CampDecor _decor = new(data);
    private readonly CampLoot _loot = new(data);
    private readonly Dictionary<int, int> _stages = [];

    private List<Field> _fields = [];
    private readonly List<Knockdown> _knockdowns = [];
    private double _nextMarkerExpiry;
    private byte[]? _unreadableState;

    private readonly record struct Knockdown(CharacterId Victim, Vector2 At, string FirstFaction, string SecondFaction, bool PlayerFight);

    public void HitResolved(World world, in CombatHit hit)
    {
        if (_unreadableState is not null) return;
        if (hit.Source is not (CombatHitSource.Melee or CombatHitSource.Projectile) ||
            !hit.VictimWasAlive || hit.VictimWasIncapacitated ||
            !world.Characters.TryResolveNext(hit.Attacker, out int attacker) ||
            world.Characters.Cold(attacker) is not { Faction: var sideA } source ||
            !world.Characters.TryResolveNext(hit.Victim, out int victim) ||
            world.Characters.Cold(victim) is not { IsPlayer: false, Faction: var sideB, Medical.Incapacitated: true } ||
            sideA == sideB || (!source.IsPlayer && !settings.TrackNpcBattles) ||
            !AggroSystem.IsEnemy(data.Relations, sideA, sideB) ||
            data.FactionId(sideA) is not { Length: > 0 } a || data.FactionId(sideB) is not { Length: > 0 } b)
            return;

        if (StringComparer.Ordinal.Compare(a, b) > 0) (a, b) = (b, a);
        var position = hit.VictimPosition;
        if (_knockdowns.Count < MaxPending && float.IsFinite(position.X) && float.IsFinite(position.Z))
            _knockdowns.Add(new Knockdown(hit.Victim, new Vector2(position.X, position.Z), a, b, source.IsPlayer));
    }
    public void SlowWorld(World world)
    {
        if (_unreadableState is not null) return;
        double now = world.GameHours;
        bool changed = Prune(world, now);
        foreach (var knockdown in _knockdowns)
        {
            // The observer only reads the engine. Assign lasting IDs here, in the serial world phase.
            var lasting = world.LastingIds.GetOrGive(knockdown.Victim);
            if (!lasting.IsNone) changed |= Count(lasting.Value, knockdown, now);
        }
        _knockdowns.Clear();
        changed |= RefreshCamps(world, now);
        if (changed || now >= _nextMarkerExpiry) Publish(now);
    }

    public void Ready(World world, bool fromSave)
    {
        if (_unreadableState is not null) { Publish(world.GameHours); return; }
        _stages.Clear();
        Prune(world, world.GameHours);
        RefreshCamps(world, world.GameHours);
        Publish(world.GameHours);
    }

    private void Publish(double now)
    {
        map.Publish(_fields, now);
        _nextMarkerExpiry = _fields.Where(field => field.ExpiresAt > now).Select(field => field.ExpiresAt)
            .DefaultIfEmpty(double.PositiveInfinity).Min();
    }

    private bool Prune(World world, double now)
    {
        bool changed = false;
        for (int i = _fields.Count - 1; i >= 0; i--)
        {
            var field = _fields[i];
            double expires = field.ExpiresAt > 0 ? BornAt(field) + CampHours : field.StartedAt + FormationHours;
            if (now < expires) continue;
            if (field.CampKey != 0)
            {
                _loot.Update(world, field.CampKey, Centre(world, field), emit: false, expire: true, field);
                CampDecor.Remove(world, field.CampKey);
                _stages.Remove(field.CampKey);
            }
            _fields.RemoveAt(i);
            changed = true;
        }

        return changed;
    }

    private bool RefreshCamps(World world, double now)
    {
        bool changed = false;
        int camps = _fields.Count(field => field.CampKey != 0);
        foreach (var field in _fields)
        {
            if (field.ExpiresAt == 0) continue;
            double age = now - BornAt(field);
            if (now - (field.LastFallenAt ?? BornAt(field)) < QuietHours || (field.CampKey == 0 && (camps >= MaxCamps || age >= LootHours))) continue;

            if (field.CampKey == 0 && (!settings.CreateCamps || _fields.Any(other => other.CampKey != 0 && WithinCampSpacing(field, other)))) continue;

            int key = field.CampKey == 0 ? NewCampKey(field) : field.CampKey;
            Vector3 centre = Centre(world, field);
            int stage = age < DebrisHours ? 0 : age < TentHours ? 1 : 2;
            if (!_stages.TryGetValue(key, out int current) || current != stage)
            {
                if (!_decor.TryPlace(world, key, centre, tent: stage < 2, debris: stage == 0))
                {
                    if (field.CampKey != 0 && age >= LootHours)
                        _loot.Update(world, key, centre, emit: false, expire: true, field);
                    continue;
                }

                _stages[key] = stage;
                if (field.CampKey == 0) { camps++; changed = true; }
                field.CampKey = key;
            }
            _loot.Update(world, key, centre, emit: settings.GenerateSalvage && age < LootHours, expire: age >= LootHours, field);
        }
        return changed;
    }

    internal static bool WithinCampSpacing(Field first, Field second) =>
        Vector2.DistanceSquared(new(first.X, first.Z), new(second.X, second.Z)) < GroupRadius * GroupRadius;

    private int NewCampKey(Field field)
    {
        ulong seed = field.Fallen[0] ^ (ulong)BitConverter.DoubleToInt64Bits(field.StartedAt);
        int key = int.MinValue + (int)((seed ^ (seed >> 32)) & 0x3FFFFFFF);
        while (_fields.Any(other => other.CampKey == key)) key++;
        return key;
    }

    private static double BornAt(Field field) => field.ExpiresAt - MarkerHours;

    private static Vector3 Centre(World world, Field field) =>
        new(field.X, world.Walkability.TerrainHeight(field.X, field.Z), field.Z);

    private bool Count(ulong victim, Knockdown hit, double now)
    {
        if (_fields.Any(field => field.Fallen.Contains(victim))) return false;

        Field? nearest = null;
        float best = GroupRadius * GroupRadius;
        foreach (var field in _fields)
        {
            if (now >= field.StartedAt + FormationHours || field.Fallen.Count >= MaxFallen ||
                field.FirstFaction != hit.FirstFaction || field.SecondFaction != hit.SecondFaction ||
                field.PlayerFight != hit.PlayerFight)
                continue;
            float distance = Vector2.DistanceSquared(hit.At, new Vector2(field.X, field.Z));
            if (distance > best || (nearest is not null && distance == best)) continue;
            nearest = field;
            best = distance;
        }

        if (nearest is null)
        {
            if (_fields.Count == MaxFields) return false;
            nearest = new Field(hit.At.X, hit.At.Y, now)
            {
                FirstFaction = hit.FirstFaction,
                SecondFaction = hit.SecondFaction,
                PlayerFight = hit.PlayerFight
            };
            _fields.Add(nearest);
        }


        nearest.Fallen.Add(victim);
        nearest.LastFallenAt = now;
        if (nearest.Fallen.Count == MinimumFallen) nearest.ExpiresAt = now + MarkerHours;
        return nearest.Fallen.Count >= MinimumFallen;
    }

    public void Write(Stream stream)
    {
        if (_unreadableState is { } raw) { stream.Write(raw); return; }
        JsonSerializer.Serialize(stream, _fields);
    }

    public void Read(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        _unreadableState = buffer.ToArray();
        _fields.Clear();
        _knockdowns.Clear();
        // Meitou logs a failed Read but can still call Write on the next save.
        // Preserve the original section verbatim until the player repairs it.
        var loaded = JsonSerializer.Deserialize<List<Field>>(_unreadableState) ?? throw new InvalidDataException("Missing battlefield state.");
        var ids = new HashSet<ulong>();
        var keys = new HashSet<int>();
        if (loaded.Count > MaxFields || loaded.Any(field => field is null || !float.IsFinite(field.X) || !float.IsFinite(field.Z) ||
            !double.IsFinite(field.StartedAt) || !double.IsFinite(field.ExpiresAt) ||
            field.Fallen is null || field.Fallen.Count is < 1 or > MaxFallen ||
            (field.Fallen.Count < MinimumFallen ? field.ExpiresAt != 0 : field.ExpiresAt < field.StartedAt + MarkerHours ||
                field.ExpiresAt >= field.StartedAt + FormationHours + MarkerHours) ||
            (field.CampKey != 0 && (field.CampKey > int.MinValue / 2 || field.ExpiresAt == 0 || !keys.Add(field.CampKey))) ||
            !ValidBattle(field) ||
            field.Fallen.Any(id => id == 0 || !ids.Add(id)) || !ValidLoot(field)))
            throw new InvalidDataException("Invalid battlefield state.");
        _fields = loaded;
        _unreadableState = null;
        _knockdowns.Clear();
    }

    private static bool ValidBattle(Field field)
    {
        if (field.FirstFaction is null && field.SecondFaction is null)
            return field.PlayerFight && field.LastFallenAt is null; // 0.1 and 0.2 saves.

        return field.FirstFaction is { Length: > 0 } a && field.SecondFaction is { Length: > 0 } b &&
            StringComparer.Ordinal.Compare(a, b) < 0 && field.LastFallenAt is double at &&
            at >= field.StartedAt && at < field.StartedAt + FormationHours;
    }

    private static bool ValidLoot(Field field) =>
        field.Loot is { Count: 0 } ||
        field.CampKey != 0 && field.Loot is { Count: 2 } &&
        field.Loot[0] is { Record: CampLoot.WeaponRecord } weapon && weapon.Tag == CampLoot.TagFor(field, 0) &&
        field.Loot[1] is { Record: CampLoot.ArmourRecord } armour && armour.Tag == CampLoot.TagFor(field, 1);
    public void Hash(ref StateHasher hash)
    {
        if (_unreadableState is { } raw)
        {
            hash.Add(raw.Length);
            foreach (byte value in raw) hash.Add((int)value);
            return;
        }
        hash.Add(_fields.Count);
        foreach (var field in _fields)
        {
            hash.Add(field.X);
            hash.Add(field.Z);
            hash.Add(BitConverter.DoubleToInt64Bits(field.StartedAt));
            hash.Add(BitConverter.DoubleToInt64Bits(field.ExpiresAt));
            hash.Add(field.CampKey);
            hash.Add(field.PlayerFight ? 1 : 0);
            hash.Add(BitConverter.DoubleToInt64Bits(field.LastFallenAt ?? -1));
            foreach (char character in field.FirstFaction ?? "") hash.Add((int)character);
            hash.Add(0);
            foreach (char character in field.SecondFaction ?? "") hash.Add((int)character);
            hash.Add(field.Loot.Count);
            foreach (var slot in field.Loot)
            {
                hash.Add(slot.Closed ? 1 : 0);
            }
            hash.Add(field.Fallen.Count);
            foreach (ulong victim in field.Fallen) hash.Add(victim);
        }
    }
}
