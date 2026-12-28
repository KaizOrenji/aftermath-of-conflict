using System.Numerics;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Game.Ui;
using Meitou.Localisation;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;
using Meitou.Simulation.Saving;

internal static class Integration
{
    private const string ModId = "kenshiprojects.dynamic-battlefields";
    private static int _checks;

    public static void Run(string installPath, string staged, string output, string language)
    {
        if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Use a new directory for the synthetic save.");
        bool french = language == "fr_FR";
        Loc.Use(new GameLanguage(language, !french, null, null, null, null));
        ModList.UseNoMods();
        Meitou.Data.World.LoadCaches.Root=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!,"cache");
        var install = GameInstall.Open(installPath);
        var data = GameDatabase.Load(LoadOrder.BaseGame(install));
        var levels = WorldLevelData.LoadBaseGame(install);
        var towns = levels.Towns().ToArray();
        var appearances = new GeneratedAppearances(data, install.Root);
        var population = PopulationData.Create(data, towns, appearances, level: levels.Level);
        var wanderer = NewGameStart.Find(NewGameStart.LoadAll(data), "Wanderer")!;
        var modPath = Path.Combine(Path.GetFullPath(staged), "Dynamic Battlefields.mod");
        var walk = new OpenGroundWalkability((_, _) => 150);
        World? active = null;
        byte[]? expectedDamaged = null;
        var runtime = typeof(ModHost).Assembly.GetName().Version!;
        var host = ModHost.Load(new ModHostOptions([new ModInfo("Dynamic Battlefields", modPath, ModSource.Local)], data, population, () => active,
            GameVersion: new CodeModVersion(runtime.Major, runtime.Minor, runtime.Build)));
        Check(host.Mods.Count == 1 && host.Notices.Count == 0 && runtime.Minor == 27 && runtime.Build == 0,
            "Installed Meitou 0.27.0 loader accepts the packaged mod");
        var ui = new UiHost();
        var registrations = host.RegisterUi((extension, folder, text) => ui.Register(extension, folder, text));
        ui.Diagnostic += diagnostic => throw diagnostic.Error;

        using var world = Open();
        var player = Enumerable.Range(0, world.Characters.HighWater).First(i => world.Characters.Cold(i)?.IsPlayer == true);
        int faction = world.Characters.Cold(player)!.Faction;
        int enemy = Enumerable.Range(0, population.Relations.Count).First(i => AggroSystem.IsEnemy(population.Relations, faction, i));
        var race = world.Characters.Cold(player)!.Race!;
        var at = world.Characters.Previous[player].Position;
        var combat = world.Systems.OfType<CombatSystem>().Single();
        world.GameHours = 96;
        Check(Markers(world).Count == 0, "A fresh Wanderer opens with an empty battlefield map");

        int ordinary = Spawn(world, at + new Vector3(30, 0, 0), enemy, race);
        Land(ordinary, lethal: false);
        Check(world.Characters.Cold(ordinary)?.Medical is { Incapacitated: false } && Markers(world).Count == 0,
            "An ordinary native combat hit on a standing opponent creates no marker");

        int friendly = Spawn(world, at + new Vector3(10, 0, 15), faction, race);
        Land(friendly);
        Check(world.Characters.Cold(friendly)?.Medical?.Dead == true && Markers(world).Count == 0,
            "Native damage to a non-hostile bystander is excluded");

        var firstAt = at + new Vector3(120, 0, 10);
        int first = Spawn(world, firstAt, enemy, race);
        int second = Spawn(world, at + new Vector3(150, 0, 40), enemy, race);
        int third = Spawn(world, at + new Vector3(200, 0, -20), enemy, race);
        int distant = Spawn(world, at + new Vector3(1600, 0, 10), enemy, race);
        Land(first);
        Land(second);
        Check(world.Characters.Cold(first)?.Medical?.Dead == true && world.Characters.Cold(second)?.Medical?.Dead == true && Markers(world).Count == 0,
            "Two nearby distinct opponents fallen to native melee stay below the threshold");
        Land(first);
        Land(distant);
        Check(Markers(world).Count == 0, "Further hits on the same body and a distant casualty cannot complete the cluster");

        Land(third);
        var marker = Markers(world).Single();
        string label = french ? "Vestiges d'un conflit" : "Conflict aftermath";
        string tooltip = french ? "3 adversaires sont tombés ici récemment." : "3 opponents fell here recently.";
        Check(marker.At == new Vector2(firstAt.X, firstAt.Z) && marker.Label == label && marker.Tooltip == tooltip,
            "The third native casualty adds a correctly placed, localized marker");
        Check(Markers(world, 0).Count == 0, "The battlefield marker is hidden at the whole-map zoom level");

        world.GameHours = 97;
        TickOnlyBattlefields(world);
        Check(world.NestBuildings.Meshes().Count == 4, "A dry battle site places a campfire, tent and barrel");
        Check(world.GroundItems.All.Count(x => x.Item.ModTag.StartsWith(ModId)) == 0, "Default aftermath camp does not spawn loot");
        marker=Markers(world).Single();
        Check(marker.Tooltip!.Contains(french ? "Abri abandonné" : "Abandoned shelter nearby."), "Map updates after camp appearance");
        string savePath = Path.GetFullPath(output);
        var save = SaveCapture.Capture(world, population, new SaveClock(4, 1, 0),
            options: new SaveCaptureOptions { DataFiles = data.Files, Levels = levels, Placements = towns, Seed = world.Seed });
        host.CaptureSaveData(world, save.ModData);
        Check(save.ModData.ContainsKey(ModId), "Meitou captures the pending and active fields in its mod sidecar");
        save.Write(savePath);
        using var reloaded = Open(savePath);
        Check(Markers(reloaded).Single() == marker, "Reloading an isolated save recreates the same native map marker");

        Check(reloaded.NestBuildings.Meshes().Count == 4, "A saved camp recreates its decor");
        Check(reloaded.GroundItems.All.Count(x=>x.Item.ModTag.StartsWith(ModId)) == 0,"Reload does not generate optional loot");
        reloaded.GameHours = 119.9;
        TickOnlyBattlefields(reloaded);
        Check(Markers(reloaded).Count == 1, "The marker still exists just before 24 game hours");
        reloaded.GameHours = 120.01;
        TickOnlyBattlefields(reloaded);
        Check(Markers(reloaded).Count == 0, "The marker disappears after 24 game hours");

        Check(reloaded.GroundItems.All.Count(x=>x.Item.ModTag.StartsWith(ModId)) == 0,"Expiry does not generate loot");
        reloaded.GameHours = 144.1;
        TickOnlyBattlefields(reloaded);
        Check(reloaded.NestBuildings.Meshes().Count == 1, "The tent and debris disappear ahead of the campfire");
        reloaded.GameHours = 168.1;
        TickOnlyBattlefields(reloaded);
        Check(reloaded.NestBuildings.Meshes().Count == 0, "The campfire disappears at final cleanup");
        using var fresh = Open();
        Check(Markers(fresh).Count == 0, "A new isolated game begins with no markers from the previous world");
        var combatants = (from a in Enumerable.Range(0, population.Relations.Count)
                          where a != faction
                          from b in Enumerable.Range(0, population.Relations.Count)
                          where b != faction && a != b && AggroSystem.IsEnemy(population.Relations, a, b)
                          select (a, b)).First();
        fresh.GameHours = 192;
        var npcAt = at + new Vector3(5500, 0, 200);
        int npc = Spawn(fresh, npcAt - new Vector3(5, 0, 0), combatants.a, race);
        var nativeCombat = fresh.Systems.OfType<CombatSystem>().Single();
        fresh.Systems.OfType<NpcFixtureHit>().Single().Enabled = true;
        for (int i = 0; i < 3; i++)
        {
            int downed = Spawn(fresh, npcAt + new Vector3(5 * i, 0, 0), combatants.b, race);
            nativeCombat.Schedule(fresh);
            nativeCombat.Apply(fresh, new Effect { Kind = CombatSystem.BlowEffect, Source = npc, Target = downed, Arg = 0, Amount = 1 });
            TickOnlyBattlefields(fresh);
            Check(fresh.Characters.Cold(downed)?.Medical?.Incapacitated == true, "NPC native melee resolved a distinct casualty");
        }
        var npcMarker = Markers(fresh).Single();
        Check(npcMarker.At == new Vector2(npcAt.X, npcAt.Z) &&
            npcMarker.Tooltip == (french ? "3 combattants sont tombés ici récemment." : "3 combatants fell here recently."),
            "A battle between two hostile NPC factions is recorded and localized");
        fresh.GameHours = 193;
        TickOnlyBattlefields(fresh);
        Check(fresh.NestBuildings.Meshes().Count == 4 && fresh.GroundItems.All.Count(x => x.Item.ModTag.StartsWith(ModId)) == 0,
            "The NPC battle produces an autonomous camp without default loot after a quiet interval");
        var freshPlayer=Enumerable.Range(0,fresh.Characters.HighWater).First(i=>fresh.Characters.Cold(i)?.IsPlayer==true);
        var nearby=npcAt+new Vector3(150,0,50);
        for (int i=0;i<3;i++)
        {
            int downed=Spawn(fresh,nearby+new Vector3(i*5,0,0),enemy,race);
            nativeCombat.Schedule(fresh);
            nativeCombat.Apply(fresh,new Effect{Kind=CombatSystem.BlowEffect,Source=freshPlayer,Target=downed,Arg=0,Amount=1});
            TickOnlyBattlefields(fresh);
        }
        fresh.GameHours=194; TickOnlyBattlefields(fresh);
        Check(Markers(fresh).Count==2,"Separate player and NPC incidents retain distinct records");
        Check(fresh.NestBuildings.Meshes().Count==4,"Nearby second incident does not duplicate the camp");
        using var corrupted = Open(savePath, damaged: true);
        TickOnlyBattlefields(corrupted);
        Check(Markers(corrupted).Count == 0, "Unreadable mod payload disables its aftermath map and events");
        var recaptured=SaveCapture.Capture(corrupted,population,new SaveClock(4,1,0),options:new SaveCaptureOptions{DataFiles=data.Files,Levels=levels,Placements=towns,Seed=corrupted.Seed});
        host.CaptureSaveData(corrupted,recaptured.ModData);
        Check(expectedDamaged is not null && recaptured.ModData.TryGetValue(ModId,out var preserved) && preserved.SequenceEqual(expectedDamaged),"Unreadable mod payload is recaptured byte-for-byte, not replaced with empty JSON");
        foreach (var registration in registrations) registration.Dispose();
        Console.WriteLine($"PASS {_checks} — {language}");

        World Open(string? load = null, bool damaged = false)
        {
            var systems = StandardSystems.Build(population, walk, new StandardSystemOptions
            {
                SynchronousPaths = true,
                Extensions = host.Simulation,
                Population = new PopulationSettings { Background = false }
            }).Systems;
            var opened = new World(new WorldSettings { Seed = 245 }, walk, [.. systems, new NpcFixtureHit()]);
            active = opened;
            if (load is null)
            {
                systems.OfType<PopulationSystem>().Single().StartPlayer(opened, wanderer);
                opened.TellReady(fromSave: false);
            }
            else
            {
                var file = SaveGame.Load(load);
                SaveLoader.Load(opened, file, population, new SaveLoadOptions { Appearances = appearances });
                if (damaged)
                {
                    byte[] damagedBytes = file.ModData[ModId];
                    int json = Array.IndexOf(damagedBytes, (byte)'[');
                    if (json < 0) throw new InvalidDataException("Fixture must contain a JSON payload");
                    damagedBytes[json] = (byte)'!';
                    expectedDamaged = damagedBytes.ToArray();
                }
                host.RestoreSaveData(opened, file.ModData);
                opened.TellReady(fromSave: true);
            }
            return opened;
        }

        IReadOnlyList<UiMapMarker> Markers(World backing, int level = 1) =>
            ui.MapMarkers(new UiMapContext(backing.Snapshot, level), group => group == "SmallPlace").Select(x => x.Marker)
                .Where(marker => marker.FromLevel <= level).ToArray();

        void Land(int victim, bool lethal = true)
        {
            world.Player.OnePunch = lethal;
            combat.Schedule(world);
            combat.Apply(world, new Effect { Kind = CombatSystem.BlowEffect, Source = player, Target = victim, Arg = 0, Amount = 1 });
            world.Player.OnePunch = false;
            TickOnlyBattlefields(world);
        }
    }

    private static bool OwnedLoot(World world, int slot, string tag)
    {
        var inv = world.Characters.Cold(slot)?.Inventory;
        return inv is not null && (inv.All().Any(item => item.ModTag == tag) ||
            inv.Searched(carriedBags: true).Any(item => item.ModTag == tag));
    }

    private sealed class NpcFixtureHit : ICombatHitFilter
    {
        internal bool Enabled { get; set; }
        public void HitLanding(World world, ref PendingHit hit)
        {
            if (Enabled) hit.Packet = new DamagePacket(500, 300, 0, 0, 1, 0);
        }
    }
    private static int Spawn(World world, Vector3 at, int faction, RaceData race)
    {
        var cold = new CharacterCold
        {
            Faction = faction, Name = "Fixture", Race = race, Stats = new CharacterStats(),
            Fighter = new Fighter(null), Medical = MedicalState.Create(race, strength: 10)
        };
        return world.Characters.Spawn(new CharacterHot { Position = at }, cold, world.Tick).Slot;
    }

    private static void TickOnlyBattlefields(World world) =>
        world.Systems.OfType<ICombatHitObserver>().Single().SlowWorld(world);

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
        _checks++;
        Console.WriteLine($"OK   {message}");
    }
}
