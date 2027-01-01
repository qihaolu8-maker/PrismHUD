# Value-only finisher snapshots. No client, SDK, save or model input.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/TacticalCore.cs","$src/Projection.cs","$src/TurnStudy.cs","$src/FinishSearch.cs","$PSScriptRoot/Cases.cs"
"Visible finish search: $([PrismHUD.FinishCases]::Run()) assertions passed"
