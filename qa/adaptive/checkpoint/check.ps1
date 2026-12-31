# Read only synthetic actors. No game, saves, plugin binaries or network.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$files='TacticalCore','Projection','RematchPlan','CheckpointProof','CheckpointReader'
Add-Type -Path (@($files|ForEach-Object {"$src\$_.cs"})+"$PSScriptRoot/Fixture.cs"+"$PSScriptRoot/Cases.cs")
"Checkpoint scope and fixed-source policy: $([PrismHUD.CheckpointCases]::Run()) assertions passed"
