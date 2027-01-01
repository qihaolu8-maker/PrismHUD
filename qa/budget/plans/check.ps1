# In-memory fixtures only: compare a constrained preview with a game that
# intrinsically has the reduced resources, then exercise the live reader.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$names='TacticalCore','Projection','PilotWatch','TurnStudy','BranchSearch','Horizon','Robust','CompassReader'
Add-Type -Path (@($names|ForEach-Object {"$src/$_.cs"})+"$PSScriptRoot/../../compass/reader/Fixture.cs"+"$PSScriptRoot/Cases.cs")
"Tactical budget and reader: $([PrismHUD.BudgetCases]::Run()) assertions passed"
