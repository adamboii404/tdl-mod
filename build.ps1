param(
    [string]$GameDir = "",
    [switch]$BuildOnly
)

$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot
$ReferenceDir = Join-Path $Root ".build-references"
$Project = Join-Path $Root "src\SurvivalFarming.csproj"

function Find-TLD {
    $programFilesX86 = [Environment]::GetFolderPath("ProgramFilesX86")
    $programFiles = [Environment]::GetFolderPath("ProgramFiles")
    $paths = @(
        (Join-Path $programFilesX86 "Steam\steamapps\common\The Long Dark"),
        (Join-Path $programFiles "Steam\steamapps\common\The Long Dark"),
        (Join-Path $programFilesX86 "Steam\steamapps\common\TheLongDark"),
        (Join-Path $programFiles "Steam\steamapps\common\TheLongDark")
    )
    foreach ($p in $paths) {
        if ((Test-Path (Join-Path $p "MelonLoader")) -and
            ((Test-Path (Join-Path $p "tld.exe")) -or (Test-Path (Join-Path $p "TheLongDark.exe")))) {
            return $p
        }
    }
    return $null
}

if ([string]::IsNullOrWhiteSpace($GameDir)) { $GameDir = $env:TLD_GAME_DIR }
if ([string]::IsNullOrWhiteSpace($GameDir)) { $GameDir = Find-TLD }
if ([string]::IsNullOrWhiteSpace($GameDir) -or !(Test-Path $GameDir)) {
    throw "The Long Dark folder was not found. Set TLD_GAME_DIR or pass -GameDir."
}
$MelonRoot = Join-Path $GameDir "MelonLoader"
if (!(Test-Path $MelonRoot)) { throw "MelonLoader not found in $MelonRoot. Install MelonLoader for TLD 2.52 first." }
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw ".NET 6 SDK is required. Install the SDK, not only the runtime." }

New-Item -ItemType Directory -Force -Path $ReferenceDir | Out-Null
$searchRoots = @($MelonRoot, (Join-Path $GameDir "Mods")) | Where-Object { Test-Path $_ }
$dlls = @()
foreach ($root in $searchRoots) {
    $dlls += Get-ChildItem $root -Filter *.dll -File -Recurse -ErrorAction SilentlyContinue
}
foreach ($file in $dlls) {
    $destination = Join-Path $ReferenceDir $file.Name
    if (!(Test-Path $destination)) { Copy-Item $file.FullName $destination }
}

$required = @(
    "MelonLoader.dll",
    "UnityEngine.CoreModule.dll",
    "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.PhysicsModule.dll",
    "UnityEngine.IMGUIModule.dll",
    "UnityEngine.SceneManagementModule.dll"
)
foreach ($name in $required) {
    if (!(Test-Path (Join-Path $ReferenceDir $name))) {
        throw "Required reference $name was not found under MelonLoader or Mods. Launch TLD once after installing MelonLoader, then retry."
    }
}

Write-Host "Building Survival Farming against local game references: $GameDir"
dotnet build $Project --configuration Release
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }

$dll = Join-Path $Root "src\bin\Release\net6.0\SurvivalFarming.dll"
if (!(Test-Path $dll)) { throw "Build did not produce $dll" }

if (!$BuildOnly) {
    $mods = Join-Path $GameDir "Mods"
    New-Item -ItemType Directory -Force -Path $mods | Out-Null
    Copy-Item $dll (Join-Path $mods "SurvivalFarming.dll") -Force
    Write-Host "Installed $mods\SurvivalFarming.dll" -ForegroundColor Green
}
