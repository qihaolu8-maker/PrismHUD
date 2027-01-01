# Pure strategy and pressure tests. No SDK, game, save or network access.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$names='TacticalCore','Projection','TurnStudy','BranchSearch','TacticalChoice','Horizon','Robust'
Add-Type -Path (@($names|ForEach-Object {"$src/$_.cs"})+"$src/RobustPilot.cs"+"$PSScriptRoot/Cases.cs")
"Robust first card: $([PrismHUD.RobustPilotCases]::Run()) assertions passed"
