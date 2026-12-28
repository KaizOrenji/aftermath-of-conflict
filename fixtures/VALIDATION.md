# Verification summary

Production and pure checks compiled against unmodified official Meitou 0.53.0 assemblies using .NET SDK 11.0.100 (zero warnings/errors). 8 pure tests: settings, spacing, old JSON and legacy tag round-trip.

These checks do not start a graphical client, a game session, or load a real save. Do not equate compile or pure checks with actual game compatibility. No logs, game data, saved state or private paths are published.

Managed integration: 28 checks each en_GB and fr_FR, official managed runtime 0.53, vanilla data read-only, synthetic isolated saves. Native loader, local marks, default no salvage, camp appearance/map update, save/reload/expiry, distinct nearby player/NPC records with camp spacing. No actual GUI or real save, optional loot-on path not revalidated.

2026-12-28: 0.4.1 regression test: the 0.53 ModHost used to recapture a malformed inner JSON section as an empty list. The patch disables aftermath activity after invalid Read, writes the exact original payload back, and tests both behaviors in the native managed host. 30 checks in EN and FR each; 8 pure; 4 clean builds. The malformed outer Meitou envelope is an engine-level limitation and cannot be preserved by this mod.

## 0.4.2 local Meitou 0.27
Exact installed managed runtime 0.27.0/API 2, production and test builds zero errors/warnings, 30/30 native managed checks each en_GB and fr_FR. Historical 0.53 build remains unchanged. No live gameplay, real saves, GUI or GPU.
