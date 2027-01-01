# Read-only synthetic game bindings plus the real ticket, damage and consent inputs.
$ErrorActionPreference='Stop'
$src=(Resolve-Path "$PSScriptRoot/../../../src").Path
$names='PilotWatch','TacticalCore','Projection','TurnStudy','BlastRisk','BlastMath','BlastReader'
Add-Type -Path (@($names|ForEach-Object {"$src/$_.cs"})+"$PSScriptRoot/Fixture.cs"+"$PSScriptRoot/Cases.cs")
"Dread blast reader: $([PrismHUD.BlastReadCases]::Run()) assertions passed"
