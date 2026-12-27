# Verification summary

Production and pure checks compiled against unmodified official Meitou 0.53.0 assemblies using .NET SDK 11.0.100 (zero warnings/errors). 8 pure tests: settings, spacing, old JSON and legacy tag round-trip.

These checks do not start a graphical client, a game session, or load a real save. Do not equate compile or pure checks with actual game compatibility. No logs, game data, saved state or private paths are published.

Managed integration: 28 checks each en_GB and fr_FR, official managed runtime 0.53, vanilla data read-only, synthetic isolated saves. Native loader, local marks, default no salvage, camp appearance/map update, save/reload/expiry, distinct nearby player/NPC records with camp spacing. No actual GUI or real save, optional loot-on path not revalidated.
