# Survival Farming — The Long Dark 2.52

A MelonLoader mod project for the Steam/Windows version of The Long Dark 2.52.

## Gameplay

- Hold **Left Ctrl** and right-click suitable outdoor ground to collect one unit of soil.
- Enter an indoor shelter and right-click a suitable floor to place a garden bed.
- Press **F6** to cycle through supported plant items currently carried.
- Right-click an empty bed to plant one selected item.
- Right-click the planted bed to water it. Each watering supports up to **24 in-game hours** of growth.
- Re-water before the 24-hour period expires. A crop needs **48 watered in-game hours** to mature.
- Right-click a mature crop to harvest **3 potatoes**.

The default plant list includes carrots, potatoes, cattail stalks, rose hips, reishi mushrooms, birch bark, prepared burdock, and old man's beard dressing. On first launch, the mod creates `MelonLoader/UserData/SurvivalFarming/plantable-items.txt`. Add any other valid in-game plant-based gear IDs there, one ID per line, then restart the game. The harvested output is always potatoes, as requested.

A small HUD shows carried soil, selected plant, bed count, and crop status. Bed and crop data are saved under MelonLoader's user data directory in `SurvivalFarming/garden.json`.

## Requirements

- The Long Dark **2.52** installed through Steam
- MelonLoader installed for the game
- **.NET 6 SDK** on the Windows build machine
- A Windows x64 **self-hosted GitHub Actions runner** installed on the same PC as the game

The mod uses reflection for game-specific methods and local references to MelonLoader/Unity assemblies. Do not commit or redistribute game, Unity, or MelonLoader DLLs.

## Build locally

Open PowerShell in the repository folder and run:

```powershell
.\build.ps1
```

This compiles `src/SurvivalFarming.csproj` and copies `SurvivalFarming.dll` to the game's `Mods` directory. If Steam installed the game in a custom library folder:

```powershell
.\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\The Long Dark"
```

Or double-click `BuildAndInstall.bat`.

## Build with GitHub Actions

The workflow at `.github/workflows/build.yml` intentionally uses a self-hosted Windows runner. GitHub-hosted runners do not have the local Steam game and MelonLoader assemblies needed by this project.

1. On the Windows PC with The Long Dark 2.52 and MelonLoader installed, open this repository on GitHub.
2. Go to **Settings → Actions → Runners → New self-hosted runner**.
3. Choose **Windows** and **x64**, then follow GitHub's displayed download/configuration commands. Keep the registration token private; do not paste it into chat or commit it to the repository.
4. Install the **.NET 6 SDK** on that PC.
5. Configure the runner to run as a service or keep its runner console open. Confirm that GitHub shows the runner as **Idle/Online**.
6. If the Steam library is not in the default location, add a repository Actions variable named `TLD_GAME_DIR` containing the full game folder path.
7. Open **Actions → Build Survival Farming DLL → Run workflow**. The workflow is manually triggered to avoid repeated builds while the self-hosted runner is offline.

A successful run publishes an artifact named `SurvivalFarming-DLL`. Download the artifact and place `SurvivalFarming.dll` in the game's `Mods` folder if you built with `-BuildOnly`.

## Tests and status

Run the standalone growth tests with:

```powershell
python .\tests\test_growth.py
```

These tests check that unwatered plants do not grow, one watering supports only 24 in-game hours, daily watering reaches the 48-hour harvest threshold, and missed watering time is not retroactively counted.

**Important:** Passing these logic tests does not prove in-game compatibility. The DLL must still be built with the target PC's actual 2.52/MelonLoader assemblies and tested in-game.