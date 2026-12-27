using System.Text.Json;
using DynamicBattlefields;

int checks = 0;
void Check(bool result, string title) { if (!result) throw new Exception(title); Console.WriteLine($"PASS {title}"); checks++; }
var defaults = new BattlefieldSettings();
Check(defaults.TrackNpcBattles && defaults.CreateCamps && !defaults.GenerateSalvage, "safe defaults, optional salvage OFF");
var origin = new Field(0, 0, 12);
Check(BattlefieldSystem.WithinCampSpacing(origin, new Field(699, 0, 12)), "within spacing excluded");
Check(!BattlefieldSystem.WithinCampSpacing(origin, new Field(700, 0, 12)), "exact spacing accepted");
Check(!BattlefieldSystem.WithinCampSpacing(origin, new Field(500, 500, 12)), "radial, not square spacing");
Check(BattlefieldSystem.WithinCampSpacing(new Field(699, 0, 12), origin), "spacing symmetric");
var old = "[{\"X\":1,\"Z\":2,\"StartedAt\":12,\"ExpiresAt\":36,\"Fallen\":[1,2,3],\"PlayerFight\":true}]";
var fields=JsonSerializer.Deserialize<List<Field>>(old)!;
Check(fields.Count == 1 && fields[0].Fallen.Count==3 && fields[0].CampKey==0 && fields[0].Loot.Count==0, "legacy save fields/defaults deserialize");
var tag=CampLoot.TagFor(fields[0],0);
Check(tag.StartsWith("kenshiprojects.dynamic-battlefields/"), "legacy item identity namespace preserved");
Check(JsonSerializer.Deserialize<List<Field>>(JsonSerializer.Serialize(fields))![0].StartedAt==12, "save field round trip");
Console.WriteLine($"{checks} pure checks passed; no engine invoked");