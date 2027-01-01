# Compare existing value snapshots only. No client, files from a run, or models.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
Add-Type -Path "$src/TacticalCore.cs","$src/Projection.cs","$src/TurnStudy.cs","$src/FinishSearch.cs","$src/DreadPlan.cs","$PSScriptRoot/Cases.cs"
"Dread pressure: $([PrismHUD.DreadPlanCases]::Run()) assertions passed"
