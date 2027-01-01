# Test the production hand reader, frame checks, ranking and single-step
# validation against disposable game objects. No native initialization.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
$files='TacticalCore','Projection','PilotWatch','TurnStudy','BranchSearch','TacticalChoice','Horizon','Robust','RobustPilot','TempoMemo','TempoLog','PilotOpening','FinishSearch','DreadPlan','FinishPilot','BattlePlanner','TacticalHook','BossScoring'
Add-Type -Path (@($files|%{"$src\$_.cs"}) + "$PSScriptRoot\Cases.cs")
"Tactical decision path: $([PrismHUD.DecisionProbe]::Run()) assertions"
