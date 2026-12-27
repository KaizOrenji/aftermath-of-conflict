# Local build (Windows PowerShell)

Requirements: .NET SDK 11.0.100 and your own official Meitou 0.53.0 DLL directory containing Meitou.Core.dll, Meitou.Data.dll, Meitou.Simulation.dll and MeitouClient.dll. These files are not included. No proprietary game data or binary is vendored.

From the repository root, with the path pointing to your existing official Meitou installation:

```powershell
$refs = 'C:\path\to\official\Meitou-0.53.0'
dotnet build Sources/DynamicBattlefields/DynamicBattlefields.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
dotnet build Sources/PureChecks/PureChecks.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
dotnet ./out/bin/PureChecks/release/PureChecks.dll
dotnet build Sources/Packager/Packager.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
if (Test-Path -LiteralPath './out/stage') { throw 'Use an empty staging directory; a second Copy-Item would nest the module.' }
Copy-Item -LiteralPath './mod/Dynamic Battlefields' -Destination ./out/stage -Recurse
dotnet ./out/bin/Packager/release/Packager.dll ./out/stage
Copy-Item -LiteralPath ./out/bin/DynamicBattlefields/release/DynamicBattlefields.Meitou.dll -Destination ./out/stage
```

The `Verification` project is retained as historical integration source from Meitou 0.25, not a current runtime certification. It may expect legacy settings, labels and fixtures. Modern game tests are still required; install neither of two versions together and use a disposable save. This source snapshot is a 0.53 candidate, not an assertion of game compatibility.

No third-party code or Meitou/Kenshi binaries are distributed. No license grant is claimed by this candidate snapshot.
## Optional managed harness

Use the complete official managed runtime and your own stock Kenshi data. No graphical client, GPU or real save is loaded; the output is a synthetic disposable fixture.

```powershell
$env:MEITOU_DATA_DIR = Join-Path (Get-Location) 'out/isolated-data'
dotnet build Sources/ManagedVerification/Verification.csproj -c Release --artifacts-path ./out -p:GameDir=$refs
dotnet ./out/bin/Verification/release/Verification.dll $refs verify 'C:\path\to\Kenshi' './out/stage' './out/synthetic-save-en' en_GB
```

Repeat with a new output directory and `fr_FR`. Do not reuse real saves.