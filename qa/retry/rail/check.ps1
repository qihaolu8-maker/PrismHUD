# Exercise the live rail orchestration and branch mask with an in-memory
# reload boundary. No plugin, save, game, or synthetic system input.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$shared="$PSScriptRoot/../../adaptive"
$files='TacticalCore','Projection','PilotWatch','PilotPulse','HubTypes','RematchPlan','CheckpointProof','RetryHandoff','RetryRail'
Add-Type -Path (@($files|ForEach-Object {"$src/$_.cs"})+@("$shared/checkpoint/Fixture.cs","$shared/handoff/Fakes.cs","$PSScriptRoot/Cases.cs"))
"Lethal restart rail: $([PrismHUD.RetryRailCases]::Run()) assertions passed"
