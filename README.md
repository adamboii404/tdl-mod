# Survival Farming — The Long Dark 2.52

This repository contains the Survival Farming mod source project for The Long Dark 2.52 (Steam / Windows).

## Build requirements

- The Long Dark 2.52 installed through Steam
- MelonLoader installed for the game
- .NET 6 SDK
- Windows self-hosted GitHub Actions runner on the PC that has the game installed. The build uses local MelonLoader and Unity assemblies; these proprietary game files are not committed.

## Build

Run `SurvivalFarmingMod/build.ps1` on the Windows PC. A self-hosted runner can run the workflow in `.github/workflows/build.yml` and publish the resulting `SurvivalFarming.dll` as an Actions artifact.

## Gameplay

Hold Left Ctrl and right-click suitable outdoor ground to collect soil. Indoors, right-click a floor to place a garden bed. Press F6 to cycle through carried plant items, then right-click a bed to plant. Right-click again to water. Crops require 48 watered in-game hours and harvest into 3 potatoes.

Do not commit game, Unity, or MelonLoader assemblies.