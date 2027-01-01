# Reuse the production search and horizon. No model, game or file-backed inputs.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/TacticalCore.cs","$src/Projection.cs","$src/TurnStudy.cs","$src/BranchSearch.cs","$src/Horizon.cs","$src/Robust.cs","$PSScriptRoot/Cases.cs"
"Robust openings: $([PrismHUD.RobustCases]::Run()) assertions passed"
