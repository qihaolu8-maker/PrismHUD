# Only pure value snapshots and synthetic identities. No game or profile.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$names='TacticalCore','Projection','TurnStudy','BranchSearch','TacticalChoice','Horizon','Robust','RobustPilot','TempoLog','TempoMemo'
Add-Type -Path (@($names|ForEach-Object {"$src/$_.cs"})+"$PSScriptRoot/Cases.cs")
"Tempo replay and history: $([PrismHUD.TempoCases]::Run()) assertions passed"
