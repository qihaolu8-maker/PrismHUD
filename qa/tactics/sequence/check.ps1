# Real turn search, route selection and HUD binding, synthetic SDK and coordinates.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot\..\..\..\src").Path
$names='TacticalCore','Projection','PilotWatch','PilotPulse','TurnStudy','BranchSearch','BattlePlanner','RouteCompare','SequenceGuide'
Add-Type -Path (@($names|ForEach-Object {"$src\$_.cs"})+"$PSScriptRoot\Fixture.cs"+"$PSScriptRoot\Cases.cs")
"Follow-up card pins: $([PrismHUD.SequenceCases]::Run()) assertions passed"
