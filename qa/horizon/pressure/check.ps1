# Pure snapshots only; no game, profile, model or network.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/TacticalCore.cs","$src/Projection.cs","$src/TurnStudy.cs","$src/BranchSearch.cs","$src/Horizon.cs","$PSScriptRoot/Cases.cs"
"Two-turn pressure: $([PrismHUD.HorizonCases]::Run()) assertions passed"
