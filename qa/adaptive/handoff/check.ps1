# Exercise real branch receipts, input cancellation and handoff logic. The
# synthetic rail counts attempts only: no engine, plugin, save or key event.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$source='TacticalCore','Projection','PilotWatch','PilotPulse','HubTypes','RematchPlan','CheckpointProof','RetryHandoff'
Add-Type -Path (@($source|ForEach-Object {"$src\$_.cs"})+
    "$PSScriptRoot/../checkpoint/Fixture.cs"+"$PSScriptRoot/Fakes.cs"+"$PSScriptRoot/Cases.cs")
"Explicit restart continuation: $([PrismHUD.HandoffCases]::Run()) assertions passed"
