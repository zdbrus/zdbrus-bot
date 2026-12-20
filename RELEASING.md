# Building and preparing a release

This project is a Windows MelonLoader mod targeting .NET 6. The DLL references assemblies generated in the installed game folder, so a plain checkout is not enough to build it.

## Build and test

For every user-visible change, review and update both the repository `README.md` and the player-facing
`release\README.txt` when their descriptions, setup steps, safety notes, or feature claims need to change.
Do not treat the changelog as a substitute for keeping either README accurate.

1. Install MelonLoader **0.7.4** or newer in the Firestone game folder. Since game 9.1.5a (Unity 6000.3), 0.7.3 crashes at startup.
2. Launch Firestone once through Steam or Epic, then close it. MelonLoader generates `MelonLoader\Il2CppAssemblies`, which the project references.
3. Install a .NET SDK, then build with the actual folder containing `Firestone.exe`:

   ```powershell
   dotnet build src -c Release -p:GameRoot="C:\Program Files (x86)\Steam\steamapps\common\Firestone"
   ```

   The build writes `src\bin\Release\net6.0\ZdbrusBot.dll`. The post-build target also copies it to `<GameRoot>\Mods`. For a staging build that does not overwrite the installed mod, override the destination:

   ```powershell
   dotnet build src -c Release `
     -p:GameRoot="C:\Program Files (x86)\Steam\steamapps\common\Firestone" `
     -p:ModsDir="C:\path\to\staging\Mods"
   ```

   Use `-p:GameRoot="..."` for a custom Steam library or Epic install. The default Steam path is set in `src\Directory.Build.props`.
4. Install the build in the game and test the changed feature. Check `MelonLoader\Latest.log`; the startup line `Zdbrus Bot ready` confirms the mod loaded.

## Package the player download

Start from the latest published `ZdbrusBot.zip` so the compatibility files, logo, license, and third-party notices stay intact. Extract it to a new, version-specific staging folder, replace `Mods\ZdbrusBot.dll` with the tested build and replace the bundled `README.txt` with `release\README.txt`, then re-create `ZdbrusBot.zip` with the package contents at its root:

```powershell
$package = Join-Path $env:TEMP "ZdbrusBot-0.7.16-package"
Expand-Archive -Path "C:\path\to\latest\ZdbrusBot.zip" -DestinationPath $package
Copy-Item "src\bin\Release\net6.0\ZdbrusBot.dll" (Join-Path $package "Mods\ZdbrusBot.dll") -Force
Copy-Item "release\README.txt" (Join-Path $package "README.txt") -Force
# Windows tar writes standard zip paths (Mods/ZdbrusBot.dll). Do not use Compress-Archive:
# Windows PowerShell 5.1 stores "Mods\ZdbrusBot.dll" with a backslash, and some extractors
# then drop a file literally named that in the game folder instead of making Mods\.
tar.exe -a -c -f "C:\path\to\output\ZdbrusBot.zip" -C $package (Get-ChildItem $package).Name
```

Verify that it contains (entries must use forward slashes):

- `Mods/ZdbrusBot.dll`
- `README.txt` describing the current release

Check that no entry name contains a backslash (this prints nothing when the zip is right):

```powershell
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::OpenRead("C:\path\to\output\ZdbrusBot.zip").Entries.FullName | Where-Object { $_ -like '*\*' }
```

The package must **not** contain anything under `MelonLoader\`. Up to 0.7.101 it bundled three Il2CppInterop 1.5.3 DLLs for MelonLoader 0.7.3; extracted over MelonLoader 0.7.4 they would replace its newer Il2CppInterop. If the latest published zip still has a `MelonLoader` folder, delete it from the staging folder before compressing.

## GitHub release

1. Set `Brand.Version` in `src\Core\Brand.cs` and add a dated section for that version at the top of `CHANGELOG.md`.
2. Commit and push the verified source changes. The repository has no bot build/release workflow; the binary zip must be built and attached manually.
3. Create a GitHub **draft release** with a matching `v<version>` tag, based on the commit containing the release source. Upload the tested package as `ZdbrusBot.zip`.
4. Before publishing, verify the release page reports the correct tag and attached asset, download the asset once, and check its contents against the list above. Confirm the bundled `README.txt` describes the current release and agrees with `README.md`. Keep the release as a draft until that check is complete; **Publish release** is the final public step.

## Crash-prevention notes

- Use MelonLoader 0.7.4 or newer. 0.7.3 cannot start the game since 9.1.5a (Unity 6000.3); it dies with "Internal CLR error (0x80131506)" right after the bot loads.
- Do not bundle MelonLoader files in the download. Users get them from the MelonLoader installer.
- Auto Update checks release availability in a separate helper, then uses another helper to install after the game exits; it does not perform network work from the game process. Keep that isolation and the update log intact.
- Do not move Unity or Il2Cpp work onto a background thread. The planner server and roster reads are deliberately serviced from the game's main-thread `Tick`; a background web thread previously crashed the game.
- A closed-menu screen-map path is not by itself a failure; log it once instead of repeatedly filling the log. See the 0.7.7 changelog entry.
