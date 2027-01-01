$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$names='TacticalCore','Projection','TurnStudy','BlastRisk','BlastMath'
Add-Type -Path (@($names|ForEach-Object {"$src/$_.cs"})+"$PSScriptRoot/Cases.cs")
"Chained explosion cost: $([PrismHUD.BlastCases]::Run()) checks passed"
