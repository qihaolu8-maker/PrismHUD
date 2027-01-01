# The same synthetic SDK as the submission fixture; no game, files or model.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$names='TacticalCore','Projection','PilotWatch','TurnStudy','BranchSearch','TacticalChoice','Horizon','Robust','RobustPilot','TempoMemo','TempoLog','PilotOpening','FinishSearch','DreadPlan','FinishPilot','BattlePlanner','TacticalHook','BossScoring'
Add-Type -Path (@($names|ForEach-Object {"$root/src/$_.cs"})+"$root/qa/nexus/driver/Cases.cs"+"$PSScriptRoot/Cases.cs")
"Dread target effects: $([PrismHUD.ImpactCases]::Run()) assertions passed"
