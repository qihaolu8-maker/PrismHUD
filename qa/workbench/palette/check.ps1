# Pure display rules, no engine, game, user file or network.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../Native20/Shared").Path
Add-Type -Path "$src/PanelPalette.cs","$PSScriptRoot/Cases.cs"
"Display palette: $([PrismHUD.PaletteCases]::Run()) assertions passed"
