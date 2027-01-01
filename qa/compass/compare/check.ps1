# In-memory replay of value-only offers; no game, profile, model or network.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/TacticalCore.cs","$src/Projection.cs","$src/TurnStudy.cs","$src/BranchSearch.cs","$PSScriptRoot/Cases.cs"
"Single-pass style comparison: $([PrismHUD.StyleCases]::Run()) assertions passed"
